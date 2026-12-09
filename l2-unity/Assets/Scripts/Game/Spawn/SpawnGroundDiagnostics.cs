using System.Collections;
using UnityEngine;

/// <summary>
/// Temporary spawn-height tracing for the 20_18 underground starting room.
/// This only observes positions and physics state; it never moves an entity.
/// </summary>
public static class SpawnGroundDiagnostics
{
    public static bool IsStartingRoom(Vector3 position)
    {
        Vector2 xz = new Vector2(position.x, position.z);
        return position.y > -110f && position.y < -45f &&
            Vector2.Distance(xz, new Vector2(211f, 540f)) < 25f;
    }

    public static void DumpGroundHits(string stage, EntityIdentity identity, Vector3 serverPosition)
    {
        string entity = Describe(identity);
        Vector3 serverL2 = VectorUtils.ConvertPosUnityToL2j(serverPosition);
        Debug.Log("[SPAWN_GROUND] stage=" + stage + " " + entity +
            " serverUnity=" + Format(serverPosition) +
            " serverL2=" + Format(serverL2));
        GroundSnapHelper.DumpSpawnHits(serverPosition, stage + " " + entity);
    }

    public static void LogResolved(string stage, EntityIdentity identity, Vector3 serverPosition)
    {
        if (identity == null)
            return;

        Debug.Log("[SPAWN_GROUND] stage=" + stage + " " + Describe(identity) +
            " resolvedUnity=" + Format(identity.Position) +
            " resolvedL2=" + Format(identity.GetL2jPos()) +
            " deltaY=" + (identity.Position.y - serverPosition.y).ToString("F4"));
    }

    public static void LogStage(string stage, GameObject go, EntityIdentity identity)
    {
        if (go == null)
            return;

        CharacterController controller = go.GetComponentInChildren<CharacterController>(true);
        string controllerState = "none";
        if (controller != null)
        {
            controllerState =
                "enabled=" + controller.enabled +
                " center=" + Format(controller.center) +
                " height=" + controller.height.ToString("F3") +
                " radius=" + controller.radius.ToString("F3") +
                " skin=" + controller.skinWidth.ToString("F3") +
                " grounded=" + controller.isGrounded +
                " flags=" + controller.collisionFlags;
        }

        Debug.Log("[SPAWN_GROUND] stage=" + stage + " " + Describe(identity) +
            " object=" + go.name +
            " unity=" + Format(go.transform.position) +
            " l2=" + Format(VectorUtils.ConvertPosUnityToL2j(go.transform.position)) +
            " identityUnity=" + (identity != null ? Format(identity.Position) : "-") +
            " active=" + go.activeInHierarchy +
            " scene=" + go.scene.path +
            " controller={" + controllerState + "}");
    }

    public static IEnumerator Watch(GameObject go, EntityIdentity identity, string label)
    {
        float[] at = { 0.25f, 1f, 2f, 4f };
        float elapsed = 0f;
        for (int i = 0; i < at.Length; i++)
        {
            yield return new WaitForSeconds(at[i] - elapsed);
            elapsed = at[i];
            if (go == null)
                yield break;
            LogStage(label + ".t" + at[i].ToString("0.##"), go, identity);
        }
    }

    static string Describe(EntityIdentity identity)
    {
        return identity == null
            ? "entity=(null)"
            : "name=" + identity.Name + " id=" + identity.Id + " npcId=" + identity.NpcId;
    }

    static string Format(Vector3 value)
    {
        return "(" + value.x.ToString("F4") + "," +
            value.y.ToString("F4") + "," + value.z.ToString("F4") + ")";
    }
}
