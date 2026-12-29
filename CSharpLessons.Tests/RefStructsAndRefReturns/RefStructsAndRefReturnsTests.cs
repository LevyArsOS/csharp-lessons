using System;
using System.Runtime.CompilerServices;
using CSharpLessons.RefStructsAndRefReturns.Data;
using Xunit;

namespace CSharpLessons.Tests.RefStructsAndRefReturns;

public class RefStructsAndRefReturnsTests
{
    [Fact]
    public void StructsAre64BytesAndAllPathsMatchWithZeroAllocations()
    {
        Assert.Equal(64, Unsafe.SizeOf<MutableTransform64>());
        Assert.Equal(64, Unsafe.SizeOf<ReadonlyTransform64>());

        var buffer = new TransformBuffer(50_000);

        double valWarm = TransformProcessors.SumPassByValue(buffer);
        double defWarm = TransformProcessors.SumInMutableDefensiveCopy(buffer);
        double roWarm = TransformProcessors.SumInReadonlyRefView(buffer);

        long b1 = GC.GetAllocatedBytesForCurrentThread();
        double valSum = TransformProcessors.SumPassByValue(buffer);
        double defSum = TransformProcessors.SumInMutableDefensiveCopy(buffer);
        double roSum = TransformProcessors.SumInReadonlyRefView(buffer);
        long b2 = GC.GetAllocatedBytesForCurrentThread();

        Assert.Equal(valWarm, valSum, precision: 4);
        Assert.Equal(defWarm, defSum, precision: 4);
        Assert.Equal(roWarm, roSum, precision: 4);
        Assert.Equal(valSum, defSum, precision: 4);
        Assert.Equal(valSum, roSum, precision: 4);
        Assert.Equal(0L, b2 - b1);
    }

    [Fact]
    public void RefReturnMutatesUnderlyingElementInPlace()
    {
        var buffer = new TransformBuffer(4);
        float before = buffer.GetByValue(2).M03;
        TransformProcessors.TranslateInPlace(buffer, 10f, -2f, 5f);
        Assert.Equal(before + 10f, buffer.GetByValue(2).M03, precision: 4);
    }
}
