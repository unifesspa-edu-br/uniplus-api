namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentosDoResultado;

using System.Data.Common;

/// <summary>Uma falha do banco, passageira (conexão perdida) ou não (restrição violada).</summary>
internal sealed class FalhaDoBancoDeTeste(bool passageira) : DbException("Falha fictícia do banco")
{
    public override bool IsTransient => passageira;
}
