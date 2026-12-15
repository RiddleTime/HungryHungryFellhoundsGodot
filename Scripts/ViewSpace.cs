using Godot;

namespace HungryHungryFellhounds;

/// The sim -> world coordinate mapping (Phase 3a): the simulation stays
/// 2D-planar; every view boundary converts sim (x, y) to world (x, 0, y).
/// The camera sits on the +Z side looking toward -Z, which reproduces the old
/// 2D screen convention exactly: screen right = sim +x, screen up = sim -y —
/// screen-convention input needs no flipping.
///
/// Yaw convention: a Node3D rotated by yaw theta maps its local +X axis to
/// (cos(theta), 0, -sin(theta)). A sim heading angle a (direction
/// (cos a, sin a) in sim x/y) therefore needs yaw = -a. SetYaw applies that.
public static class ViewSpace
{
	/// Sim point -> world point on the floor plane.
	public static Vector3 World(Vector2 p) => new Vector3(p.X, 0f, p.Y);

	/// Sim point -> world point lifted by `height` (entities sit above the floor).
	public static Vector3 World(Vector2 p, float height) => new Vector3(p.X, height, p.Y);

	/// Point the node's +X axis along the sim heading angle `a`.
	public static void SetYaw(Node3D node, float angle) =>
		node.RotationDegrees = new Vector3(0f, -Mathf.RadToDeg(angle), 0f);
}
