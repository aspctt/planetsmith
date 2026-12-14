// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System;

namespace Planetsmith.TestRunner;

/// <summary>
/// Hashes data into the fingerprints worlds are compared by. Start from EMPTY, add every
/// value in a fixed order and write the result with Format. Public so the tests of mods
/// built on Planetsmith can fingerprint what they add to a world the same way.
/// </summary>
public static class Fingerprint
{
	//// Constants
	
	// FNV-1a, 64-bit. Chosen for being short and fully specified, not for strength: it
	// only has to tell two worlds apart, and the same input must give the same hash on
	// every run, which string.GetHashCode does not promise.
	public const ulong EMPTY = 14695981039346656037UL;
	private const ulong FNV_PRIME = 1099511628211UL;
	
	//// Private Functions
	
	private static ulong AddByte(ulong hash, byte value)
	{
		return (hash ^ value) * FNV_PRIME;
	}
	
	//// Public API
	
	public static ulong Add(ulong hash, int value)
	{
		hash = AddByte(hash, (byte)value);
		hash = AddByte(hash, (byte)(value >> 8));
		hash = AddByte(hash, (byte)(value >> 16));
		return AddByte(hash, (byte)(value >> 24));
	}
	
	/// <summary>Adds a float's exact bits, so even the smallest change in a value shows.</summary>
	public static ulong Add(ulong hash, float value)
	{
		return Add(hash, BitConverter.ToInt32(BitConverter.GetBytes(value), 0));
	}
	
	public static ulong Add(ulong hash, string value)
	{
		foreach (char character in value)
		{
			hash = Add(hash, (int)character);
		}
		
		// End the string, so "ab" then "c" never hashes the same as "a" then "bc"
		return Add(hash, -1);
	}
	
	public static ulong Add(ulong hash, float[]? values)
	{
		// Sanity check
		if (values == null)
		{
			return Add(hash, -1);
		}
		
		hash = Add(hash, values.Length);
		foreach (float value in values)
		{
			hash = Add(hash, value);
		}
		return hash;
	}
	
	public static string Format(ulong hash)
	{
		return hash.ToString("x16");
	}
}
