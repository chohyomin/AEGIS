using System;
using UnityEngine;

// XOR and the comparison value provide obfuscation and basic consistency checking,
// not cryptographic security or a guarantee against tampering.
[Serializable]
public struct SafeInt
{
    private int key;
    private int value;
    private long checksum;
    private bool initialized;

    public SafeInt(int val)
    {
        if (val < 0) throw new ArgumentOutOfRangeException(nameof(val));
        key = UnityEngine.Random.Range(100, 999);
        value = val ^ key;
        checksum = (long)val + key;
        initialized = true;
    }

    public bool TryGetValue(out int result)
    {
        result = 0;
        if (!initialized || key < 100 || key >= 999) return false;
        int decoded = value ^ key;
        if (decoded < 0 || checksum != (long)decoded + key) return false;
        result = decoded;
        return true;
    }

    public void SetValue(int val)
    {
        if (val < 0) throw new ArgumentOutOfRangeException(nameof(val));
        key = UnityEngine.Random.Range(100, 999);
        value = val ^ key;
        checksum = (long)val + key;
        initialized = true;
    }
}
