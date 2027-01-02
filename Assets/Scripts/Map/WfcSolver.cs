using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Deterministic Wave Function Collapse solver for a rectangular grid of symbols.
/// Weights supply the initial possibilities and observation probabilities;
/// compatibility masks describe which symbols may be adjacent.
/// </summary>
public sealed class WfcSolver
{
    private static readonly int[] Directions = { -1, 0, 1, 0, 0, -1, 0, 1 };

    private readonly int width;
    private readonly int height;
    private readonly int symbolCount;
    private readonly float[][] weights;
    private readonly int[] compatibility;
    private readonly int[] possible;
    private readonly int[] values;
    private readonly bool[] collapsed;
    private readonly Queue<int> propagationQueue = new Queue<int>();
    private readonly System.Random random;
    private int collapsedCount;
    private bool consistent = true;

    public WfcSolver(int width, int height, float[][] weights, int[] compatibility, int seed)
    {
        if (width <= 0 || height <= 0)
        {
            throw new ArgumentException("WFC dimensions must be positive.");
        }

        if (weights == null || weights.Length != width * height || weights.Length == 0)
        {
            throw new ArgumentException("WFC weights must contain one entry per cell.", nameof(weights));
        }

        symbolCount = weights[0] == null ? 0 : weights[0].Length;
        if (symbolCount <= 0 || symbolCount > 30)
        {
            throw new ArgumentException("WFC supports between 1 and 30 symbols.", nameof(weights));
        }

        if (compatibility == null || compatibility.Length != symbolCount)
        {
            throw new ArgumentException("WFC needs one compatibility mask per symbol.", nameof(compatibility));
        }

        this.width = width;
        this.height = height;
        this.weights = weights;
        this.compatibility = compatibility;
        random = new System.Random(seed);
        possible = new int[weights.Length];
        values = new int[weights.Length];
        collapsed = new bool[weights.Length];
        int allSymbols = (1 << symbolCount) - 1;

        for (int symbol = 0; symbol < symbolCount; symbol++)
        {
            if (compatibility[symbol] < 0 || compatibility[symbol] > allSymbols)
            {
                throw new ArgumentException("WFC compatibility mask is outside the symbol range.", nameof(compatibility));
            }
        }

        for (int index = 0; index < weights.Length; index++)
        {
            if (weights[index] == null || weights[index].Length != symbolCount)
            {
                throw new ArgumentException("Every WFC cell must have the same symbol count.", nameof(weights));
            }

            int mask = 0;
            for (int symbol = 0; symbol < symbolCount; symbol++)
            {
                float weight = weights[index][symbol];
                if (float.IsNaN(weight) || float.IsInfinity(weight) || weight < 0f)
                {
                    throw new ArgumentException("WFC weights must be finite and non-negative.", nameof(weights));
                }

                if (weight > 0f)
                {
                    mask |= 1 << symbol;
                }
            }

            if (mask == 0)
            {
                throw new ArgumentException("A WFC cell has no possible symbols.", nameof(weights));
            }

            possible[index] = mask;
            if (BitCount(mask) == 1)
            {
                values[index] = FirstBit(mask);
                collapsed[index] = true;
                collapsedCount++;
            }

            // Arc consistency also has to consider uncollapsed neighbours, not
            // just cells that have already been observed.
            propagationQueue.Enqueue(index);
        }

        if (!Propagate())
        {
            throw new InvalidOperationException("WFC initial constraints are contradictory.");
        }
    }

    public bool IsComplete => collapsedCount == possible.Length;
    public int CollapsedCount => collapsedCount;
    public int SymbolCount => symbolCount;

    public int[] GetValues()
    {
        return (int[])values.Clone();
    }

    public bool IsCollapsed(int index)
    {
        ValidateIndex(index);
        return collapsed[index];
    }

    public int GetValue(int index)
    {
        ValidateIndex(index);
        return values[index];
    }

    public int GetPossibleMask(int index)
    {
        ValidateIndex(index);
        return possible[index];
    }

    /// <summary>Observes a most-constrained cell using its weighted probabilities.</summary>
    public bool CollapseNext(out int index, out int symbol)
    {
        index = -1;
        symbol = -1;
        if (!consistent || IsComplete)
        {
            return false;
        }

        List<int> candidates = MostConstrainedCells(null);
        if (candidates.Count == 0)
        {
            return false;
        }

        index = candidates[random.Next(candidates.Count)];
        symbol = ChooseSymbol(index);
        return Collapse(index, symbol);
    }

    /// <summary>
    /// Observes a compatible cell for one requested symbol. This is used by the
    /// layout pass to enforce its exact feature quotas.
    /// </summary>
    public int CollapseBest(int symbol)
    {
        if (!consistent || symbol < 0 || symbol >= symbolCount)
        {
            return -1;
        }

        List<int> candidates = MostConstrainedCells(symbol);
        if (candidates.Count == 0)
        {
            return -1;
        }

        int index = ChooseWeightedCell(candidates, symbol);
        return Collapse(index, symbol) ? index : -1;
    }

    /// <summary>Forces one symbol into a cell and propagates the new constraint.</summary>
    public bool Collapse(int index, int symbol)
    {
        if (!consistent || index < 0 || index >= possible.Length || symbol < 0 || symbol >= symbolCount)
        {
            return false;
        }

        if (collapsed[index])
        {
            return values[index] == symbol;
        }

        int bit = 1 << symbol;
        if ((possible[index] & bit) == 0)
        {
            return false;
        }

        possible[index] = bit;
        values[index] = symbol;
        collapsed[index] = true;
        collapsedCount++;
        propagationQueue.Enqueue(index);
        return Propagate();
    }

    private List<int> MostConstrainedCells(int? requiredSymbol)
    {
        var candidates = new List<int>();
        int bestCount = int.MaxValue;
        for (int index = 0; index < possible.Length; index++)
        {
            if (collapsed[index])
            {
                continue;
            }

            if (requiredSymbol.HasValue && (possible[index] & (1 << requiredSymbol.Value)) == 0)
            {
                continue;
            }

            int count = BitCount(possible[index]);
            if (count < bestCount)
            {
                bestCount = count;
                candidates.Clear();
            }

            if (count == bestCount)
            {
                candidates.Add(index);
            }
        }

        return candidates;
    }

    private int ChooseSymbol(int index)
    {
        float total = 0f;
        for (int symbol = 0; symbol < symbolCount; symbol++)
        {
            if ((possible[index] & (1 << symbol)) != 0)
            {
                total += ObservationWeight(weights[index][symbol]);
            }
        }

        float roll = (float)random.NextDouble() * total;
        for (int symbol = 0; symbol < symbolCount; symbol++)
        {
            if ((possible[index] & (1 << symbol)) == 0)
            {
                continue;
            }

            roll -= ObservationWeight(weights[index][symbol]);
            if (roll <= 0f)
            {
                return symbol;
            }
        }

        return FirstBit(possible[index]);
    }

    private int ChooseWeightedCell(List<int> candidates, int symbol)
    {
        float total = 0f;
        foreach (int index in candidates)
        {
            total += ObservationWeight(weights[index][symbol]);
        }

        float roll = (float)random.NextDouble() * total;
        foreach (int index in candidates)
        {
            roll -= ObservationWeight(weights[index][symbol]);
            if (roll <= 0f)
            {
                return index;
            }
        }

        return candidates[candidates.Count - 1];
    }

    private static float ObservationWeight(float weight)
    {
        return Mathf.Max(0.0001f, weight);
    }

    private bool Propagate()
    {
        while (propagationQueue.Count > 0)
        {
            int sourceIndex = propagationQueue.Dequeue();
            int sourceMask = collapsed[sourceIndex]
                ? 1 << values[sourceIndex]
                : possible[sourceIndex];
            int x = sourceIndex % width;
            int y = sourceIndex / width;

            for (int direction = 0; direction < 4; direction++)
            {
                int neighborX = x + Directions[direction * 2];
                int neighborY = y + Directions[direction * 2 + 1];
                if (neighborX < 0 || neighborY < 0 || neighborX >= width || neighborY >= height)
                {
                    continue;
                }

                int neighbor = neighborY * width + neighborX;
                if (collapsed[neighbor])
                {
                    int neighborMask = 1 << values[neighbor];
                    if (!MasksAreCompatible(sourceMask, neighborMask))
                    {
                        return FailPropagation();
                    }

                    continue;
                }

                int newPossible = 0;
                int neighborPossible = possible[neighbor];
                for (int candidate = 0; candidate < symbolCount; candidate++)
                {
                    int candidateBit = 1 << candidate;
                    if ((neighborPossible & candidateBit) == 0)
                    {
                        continue;
                    }

                    if (HasCompatibleSourceSymbol(sourceMask, candidate))
                    {
                        newPossible |= candidateBit;
                    }
                }

                if (newPossible == 0)
                {
                    return FailPropagation();
                }

                if (newPossible != possible[neighbor])
                {
                    possible[neighbor] = newPossible;
                    if (BitCount(newPossible) == 1)
                    {
                        values[neighbor] = FirstBit(newPossible);
                        collapsed[neighbor] = true;
                        collapsedCount++;
                    }

                    propagationQueue.Enqueue(neighbor);
                }
            }
        }

        return true;
    }

    private bool HasCompatibleSourceSymbol(int sourceMask, int candidate)
    {
        for (int source = 0; source < symbolCount; source++)
        {
            if ((sourceMask & (1 << source)) != 0 &&
                (compatibility[source] & (1 << candidate)) != 0 &&
                (compatibility[candidate] & (1 << source)) != 0)
            {
                return true;
            }
        }

        return false;
    }

    private bool MasksAreCompatible(int left, int right)
    {
        for (int leftSymbol = 0; leftSymbol < symbolCount; leftSymbol++)
        {
            if ((left & (1 << leftSymbol)) == 0)
            {
                continue;
            }

            for (int rightSymbol = 0; rightSymbol < symbolCount; rightSymbol++)
            {
                if ((right & (1 << rightSymbol)) != 0 &&
                    (compatibility[leftSymbol] & (1 << rightSymbol)) != 0 &&
                    (compatibility[rightSymbol] & (1 << leftSymbol)) != 0)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private bool FailPropagation()
    {
        consistent = false;
        return false;
    }

    private void ValidateIndex(int index)
    {
        if (index < 0 || index >= possible.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }
    }

    private static int BitCount(int mask)
    {
        int count = 0;
        while (mask != 0)
        {
            count += mask & 1;
            mask >>= 1;
        }

        return count;
    }

    private static int FirstBit(int mask)
    {
        for (int bit = 0; bit < 30; bit++)
        {
            if ((mask & (1 << bit)) != 0)
            {
                return bit;
            }
        }

        throw new InvalidOperationException("WFC mask has no symbol.");
    }
}
