using UnityEngine;

public enum NumberType
{
    Whole,
    Decimal
}

public enum AngleUnit
{
    Radians,
    Degrees
}

public static class Units
{
    public static float ConvertNumber(float value, NumberType numberType)
    {
        switch (numberType)
        {
            case NumberType.Whole:
                return value < 1f ? Mathf.Round(value * 100f) : value;
            case NumberType.Decimal:
                return value >= 1f ? Mathf.Round(value * 0.01f) : value;
            default:
                return value;
        }
    }
}
