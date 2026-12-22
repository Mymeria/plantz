using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

public sealed class FertilizerPour : MonoBehaviour
{
    [SerializeField] private Material material;
    [SerializeField] private Mesh grainMesh;
    [SerializeField] private Vector2 sizeRange = new Vector2(0.018f, 0.036f);
    [Tooltip("Posición de la boca en coordenadas locales del hueso Bone del saco.")]
    [SerializeField] private Vector3 mouthOffset = new Vector3(0, 1.45f, 0);
    [SerializeField, Min(0)] private float delay = 0.22f;
    [SerializeField, Min(0.05f)] private float duration = 0.65f;
    [SerializeField, Range(1, 100)] private int grains = 34;
    [SerializeField, Min(0)] private float spread = 0.105f;

    public void Play(Vector3 soil)
    {
        if (material != null && grainMesh != null) StartCoroutine(Pour(soil));
    }

    private IEnumerator Pour(Vector3 soil)
    {
        yield return new WaitForSeconds(delay);
        Transform bone = transform.Find("abono.001/Bone");
        if (bone == null)
            foreach (Transform child in GetComponentsInChildren<Transform>(true))
                if (child.name == "Bone") { bone = child; break; }

        var emitter = new GameObject("Gránulos de abono");
        emitter.transform.SetParent(transform, false);
        var system = emitter.AddComponent<ParticleSystem>();
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = system.main;
        main.loop = false;
        main.duration = duration + 0.6f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Shape;
        main.gravityModifier = 1f;
        main.maxParticles = grains;
        main.startRotation3D = true;
        var emission = system.emission;
        emission.enabled = false;
        var shape = system.shape;
        shape.enabled = false;
        var renderer = emitter.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Mesh;
        renderer.mesh = grainMesh;
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        system.Play();

        // Cada grano sale de la boca animada y continúa su propia trayectoria hasta la tierra.
        float start = Time.time;
        for (int i = 0; i < grains; i++)
        {
            while (Time.time - start < i * duration / grains) yield return null;
            Vector3 origin = bone != null ? bone.TransformPoint(mouthOffset) :
                transform.position + transform.TransformDirection(new Vector3(0, 0.18f, 0.08f));
            origin += Random.insideUnitSphere * 0.016f;
            Vector2 offset = Random.insideUnitCircle * spread;
            Vector3 end = soil + new Vector3(offset.x, 0.01f, offset.y);
            float height = Mathf.Max(0.01f, origin.y - end.y);
            float flight = Mathf.Sqrt(2f * height / Mathf.Max(0.1f, -Physics.gravity.y)) * Random.Range(0.75f, 1f);
            var grain = new ParticleSystem.EmitParams
            {
                position = origin,
                velocity = (end - origin) / flight - Physics.gravity * (flight * 0.5f),
                startLifetime = flight,
                startSize = Random.Range(sizeRange.x, sizeRange.y),
                rotation3D = Random.rotation.eulerAngles,
                angularVelocity3D = Random.insideUnitSphere * 420f,
                startColor = Color.Lerp(new Color32(94, 47, 22, 255), new Color32(205, 133, 69, 255), Random.value)
            };
            system.Emit(grain, 1);
        }
    }
}
