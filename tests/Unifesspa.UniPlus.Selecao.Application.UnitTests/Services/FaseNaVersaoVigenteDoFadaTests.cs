namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>O que a fase publicada diz do FADA a quem a conduz de outro módulo.</summary>
public sealed class FaseNaVersaoVigenteDoFadaTests
{
    private static readonly DateTimeOffset Instante = new(2027, 1, 29, 12, 0, 0, TimeSpan.Zero);

    [Fact(DisplayName = "A fase traz o dado que a versão vigente cita para decidir quem recebe o FADA")]
    public async Task Ler_ComFada_TrazODadoCitado() =>
        (await LerAsync(Fada("SOLICITA_FATOR_ATENUACAO"))).DadoDeElegibilidadeDoFada.Should().Be("SOLICITA_FATOR_ATENUACAO");

    [Fact(DisplayName = "Sem FADA na versão vigente, a fase não traz dado algum")]
    public async Task Ler_SemFada_SemDado() =>
        (await LerAsync(fada: null)).DadoDeElegibilidadeDoFada.Should().BeNull();

    private static async Task<FaseNaVersaoVigente> LerAsync(ConfiguracaoDoFada? fada)
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("PS 2027 — FADA");
        processo.DefinirFada(fada is not null, fada).IsSuccess.Should().BeTrue();
        VersaoConfiguracao versao = ApoioDaListaDeInscricoes.NovaVersao(processo.Id);
        IProcessoSeletivoRepository processos = Substitute.For<IProcessoSeletivoRepository>();
        processos.ObterVersaoVigenteAsync(processo.Id, Instante, Arg.Any<CancellationToken>()).Returns(versao);
        ConfiguracaoVigenteDoProcesso vigente = new(
            processos, ApoioDaListaDeInscricoes.RegistroDas((versao, ApoioDaListaDeInscricoes.EnvelopeDoProcesso(processo))));

        return (await new FaseNaVersaoVigenteDoProcesso(vigente, processos)
            .LerAsync(processo.Id, processo.CronogramaFases[0].Id, Instante, CancellationToken.None)).Value!;
    }

    private static ConfiguracaoDoFada Fada(string dado) => ConfiguracaoDoFada.Criar(
        RegrasDoCatalogoDeTeste.FadaMultiplicativo.Referencia(), 1.20m, null, dado,
        new BaseLegalCongelada(
            Guid.CreateVersion7(), "PORTARIA_UNIFESSPA_NO_2514_2023", "PORTARIA", "Portaria Unifesspa nº 2514/2023",
            "Institui inclusão regional", [("1504208", "Marabá", "PA")])).Value!;
}
