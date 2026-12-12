// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System.Collections;
using System.Collections.Generic;
using RimWorld.Planet;
using Unity.Collections;
using UnityEngine;
using Verse;

namespace Planetsmith.Overlay;

/// <summary>
/// Colours every surface tile by the current map mode. Registered on the Surface planet
/// layer via a Def patch and driven by <see cref="PlanetsmithOverlay"/>; only draws when a
/// mode is active. It is there to look at, not a gameplay layer.
/// </summary>
public class WorldDrawLayer_PlanetsmithClimate : WorldDrawLayer
{
	//// Constants
	
	private const byte OVERLAY_ALPHA = 205;
	
	// The wind arrows: how wide the shaft is and how long and wide the head, as shares of
	// the arrow's length.
	private const float SHAFT_WIDTH = 0.1f;
	private const float HEAD_LENGTH = 0.4f;
	private const float HEAD_WIDTH = 0.36f;
	private static readonly Color32 ARROW_COLOR = new(255, 255, 255, 235);
	
	//// References and State
	
	private Material? material;
	private Material? arrowMaterial;
	
	public override bool Visible => base.Visible && PlanetsmithOverlay.Mode != OverlayMode.None;
	
	public override bool VisibleWhenLayerNotSelected => false;
	
	public override bool VisibleInBackground => false;
	
	//// Private Functions
	
	private static void AddTriangle(LayerSubMesh subMesh, Vector3 first, Vector3 second, Vector3 third)
	{
		// Put the corners in the order that faces it outwards
		// Only one side of a triangle is drawn, and the planet's center is the origin.
		bool isFacingOut = Vector3.Dot(Vector3.Cross(second - first, third - first), first) > 0f;
		int baseVertex = subMesh.verts.Count;
		subMesh.verts.Add(first);
		subMesh.verts.Add(isFacingOut ? second : third);
		subMesh.verts.Add(isFacingOut ? third : second);
		for (int corner = 0; corner < 3; corner++)
		{
			subMesh.colors.Add(ARROW_COLOR);
			subMesh.tris.Add(baseVertex + corner);
		}
	}
	
	/// <summary>Lays the wind arrows over the coloured tiles.</summary>
	private void AddWindArrows()
	{
		// Draw them after the tiles, which are as transparent as they are
		arrowMaterial ??= new Material(WorldMaterials.VertexColorTransparent) { renderQueue = WorldMaterials.VertexColorTransparent.renderQueue + 1 };
		foreach (WindMapMode.Arrow arrow in WindMapMode.Arrows(planetLayer))
		{
			// Build the head, then the shaft behind it
			LayerSubMesh subMesh = GetSubMesh(arrowMaterial, out _);
			float length = Vector3.Distance(arrow.Tail, arrow.Tip);
			Vector3 neck = Vector3.Lerp(arrow.Tip, arrow.Tail, HEAD_LENGTH);
			Vector3 headSide = arrow.Across * length * HEAD_WIDTH / 2f;
			Vector3 shaftSide = arrow.Across * length * SHAFT_WIDTH / 2f;
			AddTriangle(subMesh, arrow.Tip, neck + headSide, neck - headSide);
			AddTriangle(subMesh, arrow.Tail + shaftSide, neck + shaftSide, neck - shaftSide);
			AddTriangle(subMesh, arrow.Tail + shaftSide, neck - shaftSide, arrow.Tail - shaftSide);
		}
	}
	
	//// Event Wiring
	
	public override IEnumerable Regenerate()
	{
		// Let the base layer clear the mesh
		foreach (object item in base.Regenerate())
		{
			yield return item;
		}
		
		// Draw nothing while the overlay is off
		if (PlanetsmithOverlay.Mode == OverlayMode.None)
		{
			FinalizeMesh(MeshParts.All);
			yield break;
		}
		
		// Colour every tile
		material ??= new Material(WorldMaterials.VertexColorTransparent);
		PlanetsmithOverlay.BeginBuild(planetLayer);
		NativeArray<int> vertexOffsets = planetLayer.UnsafeTileIDToVerts_offsets;
		NativeArray<Vector3> vertices = planetLayer.UnsafeVerts;
		List<Tile> tiles = planetLayer.Tiles;
		int tileCount = Mathf.Min(planetLayer.TilesCount, tiles.Count);
		for (int tileId = 0; tileId < tileCount; tileId++)
		{
			Color32 color = PlanetsmithOverlay.ColorFor(planetLayer, tileId, tiles[tileId]);
			Color32 vertexColor = new(color.r, color.g, color.b, OVERLAY_ALPHA);
			LayerSubMesh subMesh = GetSubMesh(material, out _);
			int baseVertex = subMesh.verts.Count;
			int vertexInTile = 0;
			int end = tileId + 1 < vertexOffsets.Length ? vertexOffsets[tileId + 1] : vertices.Length;
			for (int vertex = vertexOffsets[tileId]; vertex < end; vertex++)
			{
				subMesh.verts.Add(vertices[vertex]);
				subMesh.colors.Add(vertexColor);
				if (vertex < end - 2)
				{
					subMesh.tris.Add(baseVertex + vertexInTile + 2);
					subMesh.tris.Add(baseVertex + vertexInTile + 1);
					subMesh.tris.Add(baseVertex);
				}
				vertexInTile++;
			}
		}
		if (PlanetsmithOverlay.Mode == OverlayMode.Wind)
		{
			AddWindArrows();
		}
		PlanetsmithOverlay.EndBuild();
		FinalizeMesh(MeshParts.All);
	}
}
