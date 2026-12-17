using Godot;

namespace HungryHungryFellhounds;

/// Procedural sound effects (user): everything synthesized at runtime —
/// no audio assets anywhere. One-shots are baked into AudioStreamWavs at
/// startup (throw whoosh / your-catch chime / others'-catch thud / chant
/// blips / the KAMEHAME blast / the teleport blink); the sustained charge hum
/// is real-time via
/// AudioStreamGenerator and tracks the hound's charge live. Everything
/// plays through a runtime "SFX" bus with a touch of reverb for depth and
/// through AudioStreamPlayer2Ds pinned to the action (the 2D listener is
/// pinned to the arena centre — there is no camera). Headless-safe: the
/// dummy audio driver makes all of this silent no-ops.
public partial class Sfx : Node
{
	/// Set by Main at startup: the 2D audio listener is pinned here, so
	/// positional panning reads relative to the arena.
	public Vector2 ListenerCenter { get; set; } = Vector2.Zero;

	private const string BusName = "SFX";

	// Baked one-shots. Each play gets a random PitchScale offset (the 4.7
	// bindings have no AudioStreamRandomPitch), so repeats never fatigue.
	private AudioStreamWav _whoosh = null!;
	private AudioStreamWav _chimeYou = null!;
	private AudioStreamWav _thudOther = null!;
	private AudioStreamWav _blast = null!;
	private AudioStreamWav[] _blips = null!;
	private AudioStreamWav _deny = null!;
	private AudioStreamWav _blink = null!;

	// Charge hum: real-time generator, level/amp smoothed per frame.
	private AudioStreamGenerator? _humStream;
	private AudioStreamPlayer2D? _humPlayer;
	private AudioListener2D? _listener;
	private bool _humActive;
	private float _humTarget;
	private float _humLevel;
	private float _humAmp;
	private float _humPhase;
	private float _humVib;
	/// Reused stereo push buffer (task f9c74a: no per-frame allocation).
	private Vector2[] _humBuf = [];

	// False on the dummy (headless) driver — nothing is audible there.
	private bool _audioEnabled = true;

	// Charge feedback state (FelhoundView drives ChargeFeedback every frame).
	private Vector2 _chargePos;
	private float _chantTimer;
	private int _chantIndex;
	private float _lastChargeFeed;

	public override void _Ready()
	{
		// The headless/CI dummy driver plays nothing: skip generating
		// sounds there (the generator playback would linger as an ObjectDB
		// leak at shutdown, and one-shot players would pile up).
		_audioEnabled = AudioServer.GetDriverName() != "Dummy";
		EnsureBus();
		if (_audioEnabled)
		{
			// Headless (dummy driver): nothing is audible, so skip baking the
			// one-shots entirely (startup cost; task f9c74a). Play2D / hum /
			// chant are all no-ops when disabled, so the null streams are never
			// touched.
			BakeAll();
		}
		if (ListenerCenter.LengthSquared() > 0f)
		{
			// Godot 4.7: the 2D listener is a node (there is no
			// AudioServer.SetAudioPosition anymore).
			_listener = new AudioListener2D { GlobalPosition = ListenerCenter };
			AddChild(_listener);
			_listener.MakeCurrent();
		}
	}

	public override void _ExitTree()
	{
		// Release the engine-global registrations made above (current
		// listener, bus reverb) so shutdown does not report ObjectDB
		// leaks — the headless checks watch for those. The mixer holds
		// strong references to anything still "playing", so stop every
		// player (one-shots AND the hum — they are all children).
		foreach (Node child in GetChildren())
		{
			if (child is AudioStreamPlayer2D p)
			{
				p.Stop();
			}
		}
		if (_listener != null && _listener.IsCurrent())
		{
			_listener.ClearCurrent();
		}
		int idx = AudioServer.GetBusIndex(BusName);
		if (idx >= 0)
		{
			while (AudioServer.GetBusEffectCount(idx) > 0)
			{
				AudioServer.RemoveBusEffect(idx, 0);
			}
		}
		base._ExitTree();
	}

	// ---------- Public API ----------

	/// The sling: a whoosh at the passer.
	public void Throw(Vector2 at) => Play2D(_whoosh, at, -3f, 0.08f);

	/// YOU caught the stone: a bright bell motif — the "for you" cue.
	public void CatchYou(Vector2 at) => Play2D(_chimeYou, at, -1f, 0.04f);

	/// Someone else caught it: a soft muted thud (background only).
	public void CatchOther(Vector2 at) => Play2D(_thudOther, at, -9f, 0.08f);

	/// Felhound drives this every tick while its charge winds up
	/// (active=false on catch/round end stops the hum). It also auto-stops
	/// when the feeds stop arriving (round end / game over safety net).
	public void ChargeFeedback(bool active, float charge01, Vector2 at)
	{
		if (!_audioEnabled)
		{
			return; // dummy driver: no hum/chant (baked streams stay unbaked)
		}
		if (active && !_humActive)
		{
			EnsureHum();
			_chantTimer = 0.12f;
			_chantIndex = 0;
		}
		_humActive = active;
		_humTarget = Mathf.Clamp(charge01, 0f, 1f);
		_chargePos = at;
		_lastChargeFeed = (float)Time.GetTicksMsec() / 1000f;
	}

	/// The peak of the charge: the "HAAA" blast (once per hold).
	public void KameBlast(Vector2 at) => Play2D(_blast, at, -1f, 0.03f);

	/// A pass attempt during the cooldown: a short dull "denied" no.
	public void BlockedPass(Vector2 at) => Play2D(_deny, at, -6f, 0.05f);

	/// The teleport blink (user): a warp chirp at the departure spot. A blink
	/// attempted during its cooldown reuses the denied blip (Main rate-limits).
	public void Blink(Vector2 at) => Play2D(_blink, at, -4f, 0.06f);

	// ---------- Per-frame ----------

	public override void _Process(double delta)
	{
		float dt = (float)delta;
		float now = (float)Time.GetTicksMsec() / 1000f;
		if (_humActive && now - _lastChargeFeed > 0.4f)
		{
			_humActive = false; // feeds stopped (round end / game over)
		}

		// Smooth the hum level + amplitude (no clicks).
		_humLevel = Mathf.MoveToward(_humLevel, _humActive ? _humTarget : 0f, 2.5f * dt);
		float targetAmp = _humLevel > 0.01f ? Mathf.Lerp(0.05f, 0.18f, _humLevel) : 0f;
		_humAmp = Mathf.MoveToward(_humAmp, targetAmp, 1.2f * dt);

		// Chant syllables ("ka-me-ha-me..."): the rate rises with the charge.
		if (_humActive && _humLevel > 0.02f)
		{
			_chantTimer -= dt;
			if (_chantTimer <= 0f)
			{
				_chantTimer = Mathf.Lerp(0.34f, 0.13f, _humLevel);
				Play2D(_blips[_chantIndex % _blips.Length], _chargePos, -7f, 0.05f);
				_chantIndex++;
			}
		}

		PushHumFrames();
	}

	// ---------- Hum (real-time generator) ----------

	private void EnsureHum()
	{
		if (_humPlayer != null || !_audioEnabled)
		{
			return;
		}
		_humStream = new AudioStreamGenerator
		{
			MixRate = (float)AudioServer.GetMixRate(), // 4.7: PlaybackRate -> MixRate
			BufferLength = 0.06f,
		};
		_humPlayer = new AudioStreamPlayer2D
		{
			Stream = _humStream,
			Bus = BusName,
			VolumeDb = -4f,
			GlobalPosition = _chargePos,
		};
		AddChild(_humPlayer);
		_humPlayer.Play();
	}

	private void PushHumFrames()
	{
		if (_humPlayer == null || _humStream == null || !_humPlayer.Playing)
		{
			return;
		}
		_humPlayer.GlobalPosition = _chargePos; // the hum rides with the hound

		var playback = _humPlayer.GetStreamPlayback() as AudioStreamGeneratorPlayback;
		if (playback == null)
		{
			return;
		}
		int frames = playback.GetFramesAvailable();
		if (frames <= 0 || !playback.CanPushBuffer(frames))
		{
			return;
		}
		// 4.7: PushBuffer takes stereo Vector2s — reuse ONE buffer, growing
		// only if the mixer asks for more frames (task f9c74a).
		if (_humBuf.Length < frames)
		{
			_humBuf = new Vector2[frames];
		}
		Vector2[] buf = _humBuf;
		float rate = (float)AudioServer.GetMixRate();
		float level = _humLevel;
		float amp = _humAmp;
		for (int i = 0; i < frames; i++)
		{
			// Rising drone with vibrato that deepens as the charge builds.
			float freq = Mathf.Lerp(85f, 210f, level);
			float vib = 1f + (0.015f + 0.02f * level) * Mathf.Sin(_humVib);
			_humVib += Mathf.Tau * 5.5f / rate;
			_humPhase += Mathf.Tau * freq * vib / rate;
			if (_humPhase > Mathf.Tau)
			{
				_humPhase -= Mathf.Tau;
			}
			float mono = (Mathf.Sin(_humPhase)
				+ 0.45f * Mathf.Sin(_humPhase * 2f)
				+ 0.2f * Mathf.Sin(_humPhase * 3f)) * 0.55f * amp;
			// Slight stereo width: a detuned twin on the right channel.
			float right = (Mathf.Sin(_humPhase * 1.003f)
				+ 0.45f * Mathf.Sin(_humPhase * 2.006f)) * 0.55f * amp;
			buf[i] = new Vector2(mono, right);
		}
		playback.PushBuffer(buf);
	}

	// ---------- Baking ----------

	private static void EnsureBus()
	{
		// Godot 4.7 bus API: no GetBusExists (probe the index instead),
		// AddBus takes an index and SetBusName follows, and effects are
		// plain instances (no Create()).
		int idx = AudioServer.GetBusIndex(BusName);
		if (idx < 0)
		{
			AudioServer.AddBus(AudioServer.GetBusCount()); // append
			AudioServer.SetBusName(AudioServer.GetBusCount() - 1, BusName);
			idx = AudioServer.GetBusCount() - 1;
		}
		if (AudioServer.GetBusEffectCount(idx) == 0)
		{
			var reverb = new AudioEffectReverb
			{
				RoomSize = 0.45f,
				Damping = 0.25f, // 4.7: Dampening -> Damping
				Wet = 0.22f,
				Dry = 0.9f,
			};
			AudioServer.AddBusEffect(idx, reverb, 0);
		}
	}

	private void BakeAll()
	{
		float rate = (float)AudioServer.GetMixRate();
		_whoosh = ToStream(BakeWhoosh(rate, 1));
		_chimeYou = ToStream(BakeChimeYou(rate));
		_thudOther = ToStream(BakeThud(rate, 7));
		_blast = ToStream(BakeBlast(rate));
		_deny = ToStream(BakeDeny(rate));
		_blink = ToStream(BakeBlink(rate));
		_blips = new[]
		{
			ToStream(BakeBlip(rate, 520f, 11)),
			ToStream(BakeBlip(rate, 660f, 22)),
			ToStream(BakeBlip(rate, 840f, 33)),
		};
	}

	private static AudioStreamWav ToStream(float[] samples)
	{
		var data = new byte[samples.Length * 2];
		for (int i = 0; i < samples.Length; i++)
		{
			short v = (short)(Mathf.Clamp(samples[i], -1f, 1f) * short.MaxValue);
			data[i * 2] = (byte)(v & 0xFF);
			data[i * 2 + 1] = (byte)((v >> 8) & 0xFF);
		}
		return new AudioStreamWav
		{
			Format = AudioStreamWav.FormatEnum.Format16Bits,
			MixRate = (int)AudioServer.GetMixRate(),
			Stereo = false,
			Data = data,
		};
	}

	/// The throw: noise through a lowpass sweeping bright -> dark + a tick.
	private static float[] BakeWhoosh(float rate, int seed)
	{
		const float dur = 0.15f;
		int n = (int)(rate * dur);
		var s = new float[n];
		var rnd = new System.Random(seed);
		float y = 0f;
		for (int i = 0; i < n; i++)
		{
			float t = i / (float)n;
			float noise = (float)(rnd.NextDouble() * 2.0 - 1.0);
			float cutoff = Mathf.Lerp(5200f, 650f, t);
			float a = 1f - Mathf.Exp(-Mathf.Tau * cutoff / rate);
			y += a * (noise - y);
			float tick = t < 0.05f ? noise * (1f - t / 0.05f) * 0.5f : 0f;
			float env = t < 0.1f ? t / 0.1f : Mathf.Exp(-5.5f * (t - 0.1f));
			s[i] = (y * 0.85f + tick) * env * 0.75f;
		}
		return s;
	}

	/// YOUR catch: two FM bell notes up a perfect fifth — a reward motif.
	private static float[] BakeChimeYou(float rate)
	{
		const float dur = 0.5f;
		int n = (int)(rate * dur);
		var s = new float[n];
		BellNote(s, rate, 0.0f, 880f, 0.42f, 0.5f);     // A5
		BellNote(s, rate, 0.1f, 1318.5f, 0.45f, 0.42f); // E6 — "for you!"
		return s;
	}

	private static void BellNote(float[] s, float rate, float start, float freq, float dur, float amp)
	{
		int i0 = (int)(start * rate);
		int n = (int)(dur * rate);
		for (int i = 0; i < n && i0 + i < s.Length; i++)
		{
			float t = i / (float)rate;
			// FM bell: the modulator index decays fast — a glassy attack
			// settling into a soft tone.
			float index = 2.0f * Mathf.Exp(-6f * t);
			float mod = Mathf.Sin(Mathf.Tau * freq * 2.01f * t);
			float env = Mathf.Exp(-6.5f * t);
			s[i0 + i] += Mathf.Sin(Mathf.Tau * freq * t + index * mod) * env * amp;
		}
	}

	/// Everyone else's catch: a soft muted thud (background feedback).
	private static float[] BakeThud(float rate, int seed)
	{
		const float dur = 0.15f;
		int n = (int)(rate * dur);
		var s = new float[n];
		var rnd = new System.Random(seed);
		float phase = 0f;
		for (int i = 0; i < n; i++)
		{
			float t = i / (float)n;
			float freq = Mathf.Lerp(135f, 66f, t);
			phase += Mathf.Tau * freq / rate;
			float env = Mathf.Exp(-16f * t);
			float click = t < 0.04f ? (float)(rnd.NextDouble() * 2 - 1) * (1 - t / 0.04f) * 0.3f : 0f;
			s[i] = (Mathf.Sin(phase) * 0.9f + click) * env * 0.5f;
		}
		return s;
	}

	/// The blocked pass: a short dull low tone — a clear "not yet" no.
	private static float[] BakeDeny(float rate)
	{
		const float dur = 0.13f;
		int n = (int)(rate * dur);
		var s = new float[n];
		float phase = 0f;
		for (int i = 0; i < n; i++)
		{
			float t = i / (float)n;
			phase += Mathf.Tau * 180f / rate;
			float env = Mathf.Exp(-16f * t);
			// Dull low tone + a touch of its octave for body.
			s[i] = (Mathf.Sin(phase) + 0.3f * Mathf.Sin(phase * 2f)) * env * 0.42f;
		}
		return s;
	}

	/// The teleport blink: a fast upward warp chirp + sparkle air, snappy
	/// attack and short tail (~0.3 s).
	private static float[] BakeBlink(float rate)
	{
		const float dur = 0.3f;
		int n = (int)(rate * dur);
		var s = new float[n];
		var rnd = new System.Random(41);
		float phase = 0f;
		float noiseLp = 0f;
		for (int i = 0; i < n; i++)
		{
			float t = i / (float)n;
			// Rising pitch: 320 -> 1500 Hz over the first 0.16 s (smoothstep).
			float rise = Mathf.Clamp(t / 0.16f, 0f, 1f);
			float smooth = rise * rise * (3f - 2f * rise);
			float freq = Mathf.Lerp(320f, 1500f, smooth);
			phase += Mathf.Tau * freq / rate;
			float tone = Mathf.Sin(phase) + 0.35f * Mathf.Sin(phase * 2f);
			// Sparkle "air": noise through a lowpass that opens with the rise,
			// high-passed (noise - lp) so it reads as bright sparkle, not rumble.
			float noise = (float)(rnd.NextDouble() * 2 - 1);
			float a = 1f - Mathf.Exp(-Mathf.Tau * Mathf.Lerp(700f, 3000f, smooth) / rate);
			noiseLp += a * (noise - noiseLp);
			float sparkle = noise - noiseLp;
			// Envelope: snappy 20 ms attack, quick decay.
			float env = t < 0.02f ? t / 0.02f : Mathf.Exp(-9f * (t - 0.02f));
			s[i] = (tone * 0.5f + sparkle * 0.55f) * env * 0.6f;
		}
		return s;
	}

	/// A chant syllable ("ka"/"me"/"ha"): voice-ish tone + bandpassed air.
	private static float[] BakeBlip(float rate, float freq, int seed)
	{
		const float dur = 0.08f;
		int n = (int)(rate * dur);
		var s = new float[n];
		var rnd = new System.Random(seed);
		float lpHi = 0f, lpLo = 0f;
		float phase = 0f;
		for (int i = 0; i < n; i++)
		{
			float t = i / (float)n;
			float noise = (float)(rnd.NextDouble() * 2 - 1);
			// Crude bandpass: LP(3f) - LP(1.2f) = vowel-ish "air".
			float aHi = 1f - Mathf.Exp(-Mathf.Tau * freq * 3f / rate);
			float aLo = 1f - Mathf.Exp(-Mathf.Tau * freq * 1.2f / rate);
			lpHi += aHi * (noise - lpHi);
			lpLo += aLo * (noise - lpLo);
			float band = lpHi - lpLo;
			// Voice-ish: f0 with vibrato (phase-integrated) + 2nd harmonic.
			float vib = 1f + 0.03f * Mathf.Sin(Mathf.Tau * 28f * t);
			phase += Mathf.Tau * freq * vib / rate;
			float tone = Mathf.Sin(phase) + 0.4f * Mathf.Sin(phase * 2f);
			float env = t < 0.15f ? t / 0.15f : Mathf.Exp(-6f * (t - 0.15f));
			s[i] = (tone * 0.5f + band * 1.4f) * env * 0.5f;
		}
		return s;
	}

	/// The "HAAA": a rising additive-saw beam + noise air, long tail.
	private static float[] BakeBlast(float rate)
	{
		const float dur = 1.35f;
		int n = (int)(rate * dur);
		var s = new float[n];
		var rnd = new System.Random(99);
		float phase = 0f;
		float noiseLp = 0f;
		for (int i = 0; i < n; i++)
		{
			float t = i / (float)rate;
			// Rising pitch: 200 -> 560 Hz over the first 0.35 s (smoothstep).
			float rise = Mathf.Clamp(t / 0.35f, 0f, 1f);
			float smooth = rise * rise * (3f - 2f * rise);
			float freq = Mathf.Lerp(200f, 560f, smooth);
			float vib = t > 0.35f ? 1f + 0.012f * Mathf.Sin(Mathf.Tau * 6.5f * t) : 1f;
			phase += Mathf.Tau * freq * vib / rate;
			// Additive saw-ish stack (6 harmonics — band-limited enough).
			float saw = 0f;
			for (int k = 1; k <= 6; k++)
			{
				saw += Mathf.Sin(phase * k) / k;
			}
			saw *= 0.45f;
			// Beam "air": noise through a lowpass that opens with the rise.
			float noise = (float)(rnd.NextDouble() * 2 - 1);
			float a = 1f - Mathf.Exp(-Mathf.Tau * Mathf.Lerp(900f, 3200f, smooth) / rate);
			noiseLp += a * (noise - noiseLp);
			// Envelope: 40ms attack, sustain, long tail.
			float env = t < 0.04f ? t / 0.04f : Mathf.Exp(-1.7f * (t - 0.04f));
			s[i] = (saw + noiseLp * 0.6f) * env * 0.8f;
		}
		return s;
	}

	// ---------- Playback ----------

	private void Play2D(AudioStreamWav stream, Vector2 at, float volumeDb, float pitchRandom)
	{
		if (!_audioEnabled)
		{
			return;
		}
		var p = new AudioStreamPlayer2D
		{
			Stream = stream,
			Bus = BusName,
			GlobalPosition = at,
			VolumeDb = volumeDb,
			MaxDistance = 4000f, // pan carries the depth; keep falloff gentle
			// Per-play pitch offset (4.7 has no AudioStreamRandomPitch):
			// repeats never fatigue.
			PitchScale = 1f + (float)GD.RandRange(-pitchRandom, pitchRandom),
		};
		AddChild(p);
		p.Finished += p.QueueFree;
		p.Play();
	}
}