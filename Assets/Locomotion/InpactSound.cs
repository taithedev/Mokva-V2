using System;
using UnityEngine;
using Random = UnityEngine.Random;

[RequireComponent(typeof(AudioSource))]
public class InpactSound : MonoBehaviour
{
    public AudioSource source;
    public AudioClip[] clips;
    public Rigidbody rb;
    public float maxVolume = 1f;
    public float minVolume = 0.1f;
    public float maxVelocity = 10f;
    public float cooldown = 0.5f;
    public LayerMask collisionLayers;

    private float lastPlayTime;
    private Vector3 previousVelocity;

    private void Start()
    {
        if (!source) 
            source = GetComponent<AudioSource>();
        
        if (!rb) 
            rb = GetComponent<Rigidbody>();
    }

    private void FixedUpdate()
    {
        previousVelocity = rb.velocity;
    }

    private void OnTriggerEnter(Collider other)
    {
        if ((collisionLayers.value & (1 << other.gameObject.layer)) != 0)
        {
            Vector3 impactVelocity = previousVelocity - rb.velocity;
            float impactMagnitude = impactVelocity.magnitude;

            if (impactMagnitude > 0 && Time.time > lastPlayTime + cooldown)
            {
                PlayImpactSound(impactMagnitude);
                lastPlayTime = Time.time;
            }
        }
    }

    private void PlayImpactSound(float impactVelocity)
    {
        float volume = Mathf.Lerp(minVolume, maxVolume, impactVelocity / maxVelocity);
        AudioClip clip = clips[Random.Range(0, clips.Length)];
        source.PlayOneShot(clip, volume);
    }
}