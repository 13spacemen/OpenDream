using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;
using OpenDreamClient.Rendering.View3D;
using OpenDreamShared.Dream;
using OpenDreamShared.Rendering;
using Robust.Shared.GameObjects;
using Robust.Shared.Maths;

namespace Content.Tests;

/// <summary>
/// Turning dirs, movement and models in the 3D view
/// </summary>
[TestFixture]
public sealed class View3DTurnTests {
    [TestCase(AtomDirection.North, 1, AtomDirection.East)]
    [TestCase(AtomDirection.East, 1, AtomDirection.South)]
    [TestCase(AtomDirection.West, 1, AtomDirection.North)]
    [TestCase(AtomDirection.North, -1, AtomDirection.West)]
    [TestCase(AtomDirection.Northeast, 2, AtomDirection.Southwest)]
    [TestCase(AtomDirection.Southeast, 5, AtomDirection.Southwest)]
    [TestCase(AtomDirection.None, 3, AtomDirection.None)]
    public void TurnsDirs(AtomDirection direction, int quarterTurns, AtomDirection expected) {
        Assert.That(View3DTurn.TurnDirection(direction, quarterTurns), Is.EqualTo(expected));
    }

    [Test]
    public void TurningAMaskKeepsItsOtherBits() {
        Assert.That(View3DTurn.TurnMask(16 | 1 | 4, 1), Is.EqualTo(16 | 4 | 2));
    }

    [Test]
    public void StepsAgreeWithDirs([Range(0, 3)] int heading) {
        var direction = View3DTurn.TurnDirection(AtomDirection.North, heading);
        var step = View3DTurn.HeadingStep(heading);

        Assert.Multiple(() => {
            Assert.That(View3DTurn.HeadingOf(direction), Is.EqualTo(heading));
            Assert.That(View3DTurn.HeadingOf(step), Is.EqualTo(heading));
            Assert.That(View3DTurn.StepOf(direction), Is.EqualTo(step));
            Assert.That(View3DTurn.DirectionOf(step), Is.EqualTo(direction));
            Assert.That(View3DTurn.FacingStep(View3DTurn.FacingOf(direction)), Is.EqualTo(step));
            Assert.That(View3DTurn.TurnClockwise(Vector2.UnitY, heading), Is.EqualTo((Vector2)step));
        });
    }

    private static readonly HashSet<string> Verbs = [".north", ".east", ".south", ".west", "northface", "eastface", "say"];

    private static View3DMovement MakeMovement() {
        var rules = new ClientView3DRulesManager();
        rules.Set(new View3DRules { TurnVerbs = ["MoveKey", "Step"] });
        return new View3DMovement(rules, Verbs.Contains);
    }

    [TestCase(".north", 1, ".east")]
    [TestCase(".north", 2, ".south")]
    [TestCase(".north", 0, ".north")]
    [TestCase("northface", 1, "eastface")]
    [TestCase("northface", 2, "northface", Description = "There's no southface")]
    [TestCase(".northwest", 1, ".northwest", Description = "Games use these as hotkeys")]
    [TestCase("say north", 1, "say north")]
    [TestCase("say", 1, "say")]
    [TestCase("", 1, "")]
    [TestCase("MoveKey 1", 1, "MoveKey 4")]
    [TestCase("movekey 5 extra", 2, "movekey 10 extra")]
    [TestCase("MoveKey up", 1, "MoveKey up")]
    [TestCase("MoveKey", 1, "MoveKey")]
    [TestCase("Throw 1", 1, "Throw 1")]
    public void TurnsMovementCommands(string command, int heading, string expected) {
        Assert.That(MakeMovement().Turn(command, heading, repeating: false), Is.EqualTo(expected));
    }

    [Test]
    public void ReleasesKeysAsTheyWerePressed() {
        var movement = MakeMovement();

        Assert.That(movement.Turn("MoveKey 1 1", 1, false), Is.EqualTo("MoveKey 4 1"));
        Assert.That(movement.Turn("MoveKey 1 0", 2, false), Is.EqualTo("MoveKey 4 0"), "The camera turned in between");
        Assert.That(movement.Turn("MoveKey 1 0", 2, false), Is.EqualTo("MoveKey 1 0"), "It isn't held anymore");

        Assert.That(movement.Turn(".north", 1, true), Is.EqualTo(".east"));
        Assert.That(movement.Release(".north"), Is.EqualTo(".east"));
        Assert.That(movement.Release(".north"), Is.EqualTo(".north"));
    }

    [Test]
    public void ModelsTurnAboutTheirPivot([Range(0, 3)] int facing) {
        var sprite = new View3DSprite {
            ModelOrigin = new Vector2(10, 20),
            ModelPivot = new Vector2(1, 0.5f), // Two tiles wide, one deep
            ModelFacing = facing
        };
        var front = sprite.ModelToGround(new Vector2(1, 0));
        var point = new Vector2(1.75f, 0.25f);

        Assert.That(sprite.ModelToGround(sprite.ModelPivot), Is.EqualTo(new Vector2(11, 20.5f)));
        Assert.That(front, Is.EqualTo(new Vector2(11, 20.5f) + (Vector2)View3DTurn.FacingStep(facing) * 0.5f));
        Assert.That(Vector2.Distance(sprite.GroundToModel(sprite.ModelToGround(point)), point), Is.LessThan(0.0001f));
    }

    /// <summary>
    /// A room with the models at the given places in it, '#' being walls. Finds the way the first one faces.
    /// </summary>
    private static int FindFacing(string[] rows, Vector2i tile, Vector2i? movedTo = null) {
        var size = rows.Length;
        var tiles = new View3DTiles();
        var facings = new ModelFacings(tiles);
        var uid = new EntityUid(1);
        var facing = -1;

        foreach (var place in new[] { tile, movedTo ?? tile }) {
            tiles.Begin(new Vector2i(size / 2, size / 2), new ViewRange(size - 2, size - 2));
            tiles.Visibility = new ViewAlgorithm.Tile?[size, size];
            for (var x = 0; x < size; x++) {
                for (var y = 0; y < size; y++) {
                    var isWall = rows[size - 1 - y][x] == '#';
                    tiles.Visibility[x, y] = new ViewAlgorithm.Tile { Opaque = isWall, OpaqueTurf = isWall };
                }
            }

            facings.Begin();
            facing = facings.Find(uid, place);
        }

        return facing;
    }

    private static readonly string[] Room = [
        "#####",
        "#...#",
        "#...#",
        "#...#",
        "#####"
    ];

    [TestCase(2, 3, 0, Description = "At the north wall, facing south")]
    [TestCase(2, 1, 2)]
    [TestCase(1, 2, 3, Description = "At the west wall, facing east")]
    [TestCase(3, 2, 1)]
    [TestCase(2, 2, 0, Description = "In the middle")]
    public void ModelsFaceAwayFromWalls(int x, int y, int facing) {
        Assert.That(FindFacing(Room, new Vector2i(x, y)), Is.EqualTo(facing));
    }

    [Test]
    public void ModelsKeepFacingThatWayAsTheyMove() {
        Assert.That(FindFacing(Room, new Vector2i(1, 2), new Vector2i(2, 2)), Is.EqualTo(3), "Into the room");
        Assert.That(FindFacing(Room, new Vector2i(1, 2), new Vector2i(3, 2)), Is.EqualTo(1), "Not into the other wall");
    }
}
