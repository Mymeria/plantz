using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

// La armadura del FBX gira durante el vertido. Las gotas ya emitidas permanecen en el mundo.
public sealed class WaterPour : MonoBehaviour
{
    [SerializeField] private Material waterMaterial;
    [SerializeField] private Mesh pixel;
    [SerializeField] private Transform nozzle;
    [Tooltip("Desplazamiento en metros respecto al pivote animado. Si asignas una punta, usa cero.")]
    [SerializeField] private Vector3 tipOffset = new Vector3(0, .41f, .224f);
    [SerializeField, Min(0)] private float delay = .27f;
    [SerializeField, Min(.05f)] private float duration = .65f;
    [SerializeField, Range(20, 350)] private int dropsPerSecond = 215;
    [SerializeField, Min(0)] private float spread = .09f;

    public void Play(Vector3 soil)
    {
        if (waterMaterial == null || pixel == null) return;
        if (nozzle == null)
        {
            nozzle = transform.Find("regadera.001");
            if (nozzle == null)
                foreach (var child in GetComponentsInChildren<Transform>(true))
                    if (child.name == "Bone") { nozzle = child.parent; break; }
        }
        StartCoroutine(Pour(soil));
    }

    private IEnumerator Pour(Vector3 soil)
    {
        yield return new WaitForSeconds(delay);
        var emitter = new GameObject("Agua y salpicaduras");
        emitter.transform.SetParent(transform, false);
        var water = emitter.AddComponent<ParticleSystem>();
        water.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = water.main;
        main.loop = false;
        main.duration = duration + .55f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Shape;
        main.gravityModifier = 1f;
        main.startSize3D = true;
        main.maxParticles = 256;
        var emission = water.emission;
        emission.enabled = false;
        var shape = water.shape;
        shape.enabled = false;
        var renderer = water.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Mesh;
        renderer.mesh = pixel;
        renderer.sharedMaterial = waterMaterial;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        water.Play();

        float start = Time.time;
        float nextSplash = float.PositiveInfinity;
        int emitted = 0;
        while (Time.time - start < duration + .25f)
        {
            float elapsed = Time.time - start;
            Vector3 tip = nozzle != null ? nozzle.position + nozzle.rotation * (tipOffset * transform.lossyScale.x) : transform.position;
            int count = Mathf.FloorToInt(Mathf.Min(elapsed, duration) * dropsPerSecond);
            while (emitted < count)
            {
                emitted++;
                Vector3 from = tip + Random.insideUnitSphere * .029f;
                Vector2 scatter = Random.insideUnitCircle * spread;
                Vector3 hit = soil + new Vector3(scatter.x, .025f, scatter.y);
                float flight = Mathf.Clamp(Mathf.Sqrt(Mathf.Max(.01f, from.y-hit.y) / 6f), .12f, .32f);
                Vector3 speed = (hit-from)/flight - Physics.gravity * (.5f * flight);
                float size = Random.Range(.012f, .026f);
                water.Emit(new ParticleSystem.EmitParams {
                    position = from, velocity = speed, startLifetime = flight,
                    startSize3D = new Vector3(size, size * Random.Range(1.4f, 3.6f), size),
                    startColor = Color.Lerp(new Color32(31,122,246,255), new Color32(146,239,255,255), Random.value)
                }, 1);
                if (emitted == 1) nextSplash = elapsed + flight;
            }
            while (elapsed >= nextSplash)
            {
                nextSplash += .022f;
                Vector2 dir = Random.insideUnitCircle.normalized;
                float rise = Random.Range(.45f, 1.05f);
                water.Emit(new ParticleSystem.EmitParams {
                    position = soil + new Vector3(dir.x * spread, .025f, dir.y * spread),
                    velocity = new Vector3(dir.x * .48f, rise, dir.y * .48f),
                    startLifetime = 2f * rise / Mathf.Max(.1f, -Physics.gravity.y),
                    startSize3D = Vector3.one * Random.Range(.014f,.028f),
                    startColor = new Color32(150,237,255,255)
                }, 1);
            }
            yield return null;
        }
    }
}
