// WHAT: The simulated stock as a 2.5D heightmap: one top Z per cell over the Stock block, plus a flag per
// cell for rapid moves that went through material (cam-simulator.md).
// HOW: Cell (ix, iy) is centred at (X0 + (ix + .5) * Cell, Y0 + (iy + .5) * Cell), row-major with Nx per
// row. Z starts at the stock top and never goes below the stock bottom. Cells are square, sized so that
// the long side of the stock holds about `cellsLong` cells.
using CutSense.Core.Model;

namespace CutSense.Core.Cam.Simulation;

public sealed class StockHeightmap
{
    public double X0 { get; }
    public double Y0 { get; }
    public double Cell { get; }
    public int Nx { get; }
    public int Ny { get; }
    public double Top { get; }
    public double Bottom { get; }
    public float[] Z { get; }

    /// <summary>1 where a rapid move cut into material.</summary>
    public byte[] Flag { get; }

    public StockHeightmap(Stock stock, int cellsLong)
    {
        if (stock.SizeX <= 0 || stock.SizeY <= 0 || stock.SizeZ <= 0)
            throw new ArgumentException("The stock is not defined: set its X, Y and Z sizes.");
        X0 = stock.OffsetX;
        Y0 = stock.OffsetY;
        Top = stock.Surface;
        Bottom = stock.Surface - stock.SizeZ;
        Cell = Math.Max(stock.SizeX, stock.SizeY) / Math.Max(cellsLong, 2);
        Nx = Math.Max(1, (int)Math.Ceiling(stock.SizeX / Cell - 1e-9));
        Ny = Math.Max(1, (int)Math.Ceiling(stock.SizeY / Cell - 1e-9));
        Z = new float[Nx * Ny];
        Flag = new byte[Nx * Ny];
        Reset();
    }

    public void Reset()
    {
        Array.Fill(Z, (float)Top);
        Array.Clear(Flag);
    }

    public double CellX(int ix) => X0 + (ix + 0.5) * Cell;

    public double CellY(int iy) => Y0 + (iy + 0.5) * Cell;
}
