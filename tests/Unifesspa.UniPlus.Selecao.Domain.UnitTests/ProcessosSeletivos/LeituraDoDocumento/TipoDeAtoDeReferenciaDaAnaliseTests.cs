namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class TipoDeAtoDeReferenciaDaAnaliseTests
{
    [Theory]
    [InlineData(null, "CONVOCACAO", true, "CONVOCACAO")]
    [InlineData("CONVOCACAO", "RESULTADO", true, "RESULTADO")]
    [InlineData("CONVOCACAO", null, true, null)]
    [InlineData("CONVOCACAO", null, false, "CONVOCACAO")]
    public void Retificada_TipoAlteradoOuMantido_ConservaValorEsperado(string? anterior, string? novo, bool alterado, string? esperado)
    {
        IdentidadeDoProcessoDeclarada identidade = new(null, null, null, null, null) { TipoDeAtoDeReferenciaDaAnalise = anterior };
        PlanoDaRetificacao plano = PlanoDaRetificacao.DosPeriodos(new([], [])) with
        {
            MudaOTipoDeAtoDeReferenciaDaAnalise = alterado,
            TipoDeAtoDeReferenciaDaAnalise = novo,
        };
        identidade.Retificada(plano).TipoDeAtoDeReferenciaDaAnalise.Should().Be(esperado);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("CONVOCACAO")]
    public void Ler_TipoDeclarado_ConservaNaIdentidade(string? tipo)
    {
        IdentificacaoNoDocumento identificacao = new(null, null, null, null, null, null, null)
        {
            TipoDeAtoDeReferenciaDaAnalise = tipo,
        };

        IdentidadeDoProcessoDeclarada identidade = LeituraDaIdentificacao.Ler(identificacao, new(DateTimeOffset.UnixEpoch)).Identidade;

        identidade.TipoDeAtoDeReferenciaDaAnalise.Should().Be(tipo);
        identidade.ComIdentificadorLegivel(IdentificadorLegivel.Criar("processo-exemplo").Value).TipoDeAtoDeReferenciaDaAnalise.Should().Be(tipo);
    }
}
