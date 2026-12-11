using Pes6Research;

namespace Pes6Research.Tests;

public class SandboxTests
{
    [Fact]
    public void The_ball_starts_in_front_of_the_player_and_is_aimed_back_at_him()
    {
        // facing 0x4000 is -z: the ball starts 800 units towards -z, flies towards +z (0xC000)
        var s = SandboxCommand.Aim(1000, 2000, 0x4000, 800, 400, 21000);
        Assert.Equal(1000, s.X, 1);
        Assert.Equal(1200, s.Z, 1);
        Assert.Equal(-400, s.Height);
        Assert.Equal(0xC000, s.Direction);
        // 800 units at 5 units a ms: 160 ms, start at -7.7 x 160 / 2 (upwards)
        Assert.Equal(-616, s.VerticalSpeed, 1);
    }

    [Fact]
    public void The_shot_fills_both_positions_the_vertical_speed_the_speed_and_the_direction_and_nothing_else()
    {
        var block = Enumerable.Repeat((byte)0xAB, 0x4A).ToArray();
        SandboxCommand.Fill(block, new SandboxCommand.Shot(1, -2, -3, -4, 5, 0x1234));
        Assert.Equal(1f, BitConverter.ToSingle(block, 0x00));
        Assert.Equal(-3f, BitConverter.ToSingle(block, 0x04));
        Assert.Equal(-2f, BitConverter.ToSingle(block, 0x08));
        Assert.Equal(1f, BitConverter.ToSingle(block, 0x10));
        Assert.Equal(-3f, BitConverter.ToSingle(block, 0x14));
        Assert.Equal(-2f, BitConverter.ToSingle(block, 0x18));
        Assert.Equal(-4f, BitConverter.ToSingle(block, 0x20));
        Assert.Equal(5, BitConverter.ToInt32(block, 0x40));
        Assert.Equal(0x1234, BitConverter.ToUInt16(block, 0x48));
        Assert.Equal(0xAB, block[0x0C]);
        Assert.Equal(0xAB, block[0x44]);
    }
}
