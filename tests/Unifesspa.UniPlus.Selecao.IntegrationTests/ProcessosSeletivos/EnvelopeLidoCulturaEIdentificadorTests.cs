namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using System.Globalization;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed class EnvelopeLidoCulturaEIdentificadorTests
{
    [Fact]
    public void Reidratar_CulturaPtBr_ReproduzOsBytes()
    {
        CultureInfo anterior = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("pt-BR");
            CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator.Should().Be(",");
            ProcessoSeletivo processo = ExemploDeProcessoSeletivoProcessoRico.ProcessoRico();
            SnapshotCanonico congelado = ExemploDeProcessoSeletivo.Canonicalizador.Canonicalizar(ExemploDeProcessoSeletivoEntrada.Entrada(processo));
            FidelidadeDoEnvelopeDeTeste.Conferir(processo, ExemploDeProcessoSeletivoEntrada.VersaoDeAbertura(processo, congelado.Bytes), congelado);
        }
        finally
        {
            CultureInfo.CurrentCulture = anterior;
        }
    }
}
