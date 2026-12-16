namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.Bancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ChavesDasBancasNaEdicaoTests
{
    [Fact]
    public void DasEtapas_ComBancaDaFase_ReservaAChaveDaFase()
    {
        ProcessoSeletivo processo = ProcessoComCorrecaoIndependente.ComBancaDaFase(3);
        ChavesDasBancasDoProcesso chaves = ChavesDasBancasNaEdicao.DasEtapas(processo, []);

        chaves.Formar("BANCA").Valor.Should().Be("banca_2");
    }

    [Fact]
    public void DasFases_ComBancaDaEtapa_ReservaAChaveDaEtapa()
    {
        ProcessoSeletivo processo = ProcessoComCorrecaoIndependente.ComBancaDaFase(3, bancaDaEtapaComChaveBanca: true);
        ChavesDasBancasDoProcesso chaves = ChavesDasBancasNaEdicao.DasFases(processo, []);

        chaves.Formar("BANCA").Valor.Should().Be("banca_2");
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Edicao_ChaveDeBancaRetirada_ReservaSufixo(bool nasEtapas)
    {
        (ProcessoSeletivo processo, _) = ProcessoComCorrecaoIndependente.PublicadoComBancaRedeclarada(3);
        IdentidadeDaBanca identidade = processo.IdentidadesDasBancas.Single(banca => banca.Lugar == LugarDaBanca.Etapa);
        string lugar = processo.Etapas.Single().Chave.Valor;
        PlanoDaRetificacao plano = new(new([], []), null)
        { NumeroDaVersaoNova = 2, BancasRetiradas = [new(LugarDaBanca.Etapa, lugar, identidade.Chave, identidade.Id, "/bancas")] };
        processo.AplicarDocumentoDaRetificacao(plano).IsSuccess.Should().BeTrue();
        ChavesDasBancasDoProcesso chaves = nasEtapas
            ? ChavesDasBancasNaEdicao.DasEtapas(processo, [])
            : ChavesDasBancasNaEdicao.DasFases(processo, []);
        chaves.Formar(identidade.Chave.Valor.ToUpperInvariant()).Valor.Should().Be($"{identidade.Chave.Valor}_2");
    }
}
