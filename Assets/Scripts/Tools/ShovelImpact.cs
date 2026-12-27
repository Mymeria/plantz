using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

public sealed class ShovelImpact : MonoBehaviour
{
    [SerializeField] private Material soilMaterial;
    [SerializeField] private Material dustMaterial;
    [SerializeField] private Mesh chunk;
    [SerializeField, Range(0f, 1.2f)] private float impactDelay = .54f;
    [SerializeField, Range(5, 100)] private int clods = 40;
    [SerializeField, Range(.1f, 1f)] private float radius = .43f;
    [SerializeField, Range(.1f, .65f)] private float height = .46f;
    [SerializeField, Range(0, 24)] private int sparks = 10;

    public void Play(Vector3 ground)
    {
        StartCoroutine(Dig(ground));
    }

    private IEnumerator Dig(Vector3 ground)
    {
        yield return new WaitForSeconds(impactDelay);
        // El impacto ya pertenece al suelo aunque el jugador suelte la herramienta.
        var root = new GameObject("Impacto de pala");
        root.transform.position = ground + Vector3.up * .012f;
        Destroy(root, 1.4f);
        ParticleSystem earth = Burst(root.transform, "Terrones", soilMaterial, chunk);
        ParticleSystem dust = Burst(root.transform, "Polvo", dustMaterial, null);
        float gravity = Mathf.Max(.1f, -Physics.gravity.y);
        for (int i = 0; i < clods + sparks; i++)
        {
            bool spark = i >= clods;
            Vector3 dir = Direction();
            float up = Mathf.Sqrt(2f * gravity * height) * Random.Range(.42f, 1f);
            float flight = 2f * up / gravity;
            float size = i % 5 == 0 ? Random.Range(.055f,.09f) : Random.Range(.014f,.046f);
            earth.Emit(new ParticleSystem.EmitParams {
                position = dir * Random.Range(.01f,.085f),
                velocity = dir * (radius * Random.Range(.4f,1.25f) / flight) + Vector3.up * up,
                startSize3D = spark ? new Vector3(.012f,.065f,.012f) : new Vector3(size,size*.72f,size*.86f),
                rotation3D = spark ? Quaternion.FromToRotation(Vector3.up, Vector3.up + dir).eulerAngles : Random.rotation.eulerAngles,
                angularVelocity3D = spark ? Vector3.zero : Random.insideUnitSphere * 670f,
                startLifetime = spark ? flight * .55f : flight,
                startColor = spark ? Color.Lerp(new Color32(255,162,29,255), Color.white, Random.value)
                    : Color.Lerp(new Color32(68,34,21,255), new Color32(176,104,50,255), Random.value)
            }, 1);
        }
        for (int i = 0; i < 16; i++)
        {
            Vector3 dir = Direction();
            dust.Emit(new ParticleSystem.EmitParams {
                position = dir * .06f,
                velocity = dir * radius * Random.Range(.65f,1.55f) + Vector3.up * Random.Range(.12f,.42f),
                startSize = Random.Range(.21f,.42f),
                startLifetime = Random.Range(.38f,.78f),
                startColor = new Color32(194,144,93,150)
            }, 1);
        }
    }

    private static Vector3 Direction()
    {
        Vector2 d = Random.insideUnitCircle.normalized;
        return new Vector3(d.x, 0, d.y);
    }

    private static ParticleSystem Burst(Transform root, string label, Material material, Mesh mesh)
    {
        var obj = new GameObject(label);
        obj.transform.SetParent(root, false);
        var ps = obj.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = false;
        main.duration = 1f;
        main.maxParticles = mesh != null ? 128 : 16;
        main.startSize3D = main.startRotation3D = mesh != null;
        main.gravityModifier = mesh != null ? 1f : 0f;
        var emission = ps.emission;
        emission.enabled = false;
        var shape = ps.shape;
        shape.enabled = false;
        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        if (mesh != null)
        {
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = mesh;
        }
        else
        {
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white,0), new GradientColorKey(Color.white,1) },
                new[] { new GradientAlphaKey(1,0), new GradientAlphaKey(0,1) });
            fade.color = gradient;
        }
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, mesh != null ?
            new AnimationCurve(new Keyframe(0,1),new Keyframe(.72f,.97f),new Keyframe(1,0)) :
            AnimationCurve.EaseInOut(0,.4f,1,1.35f));
        ps.Play();
        return ps;
    }
}
