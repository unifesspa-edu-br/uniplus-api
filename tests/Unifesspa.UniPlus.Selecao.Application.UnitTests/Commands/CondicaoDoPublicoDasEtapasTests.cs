namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport.CenariosDeDefinirEtapas;

public sealed class CondicaoDoPublicoDasEtapasTests
{
    private static IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>> Condicao(string dado, string valor) =>
        [[new(dado, "IGUAL", JsonSerializer.SerializeToElement(valor))]];

    private static EtapaProcessoInput Entrada(Guid? id = null) =>
        EtapaInput("Prova", CaraterEtapa.Classificatoria, TipoProvaObjetivaOrigemId, 1m, null, 1, id);

    private static Task<Result> ExecutarComRelogioFixo(ProcessoSeletivo processo, EtapaProcessoInput etapa) =>
        Executar(new DefinirEtapasCommand(processo.Id, [etapa]), RepositorioCom(processo), Substitute.For<IUnitOfWork>(),
            cadastros: new CadastrosDeApoioDeDefinirEtapas(Instantes: new LeituraDoInstanteDoComando(
                new FakeTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)), new ResolvedorFusoDeTeste())));

    [Fact]
    public async Task Handle_CondicaoDeclarada_GravaEProjetaAlternativas()
    {
        ProcessoSeletivo processo = ProcessoSemEtapas();
        Result resultado = await ExecutarComRelogioFixo(processo, Entrada() with { CondicaoDoPublico = Condicao("COR_RACA", "PARDA") });
        resultado.IsSuccess.Should().BeTrue();
        EtapaProcesso etapa = processo.Etapas.Single();
        etapa.CondicaoDoPublico!.Clausulas.Single().Condicoes.Single().Dado.Should().Be("COR_RACA");
        ApoioDaProjecaoDasBancas.ProjetarEtapa(etapa).CondicaoDoPublico!.Single().Single().Dado.Should().Be("COR_RACA");
    }

    [Fact]
    public async Task Handle_CondicaoSubstituida_TrocaEConservaEtapa()
    {
        ProcessoSeletivo processo = ProcessoSemEtapas();
        (await ExecutarComRelogioFixo(processo, Entrada() with { CondicaoDoPublico = Condicao("COR_RACA", "PARDA") })).IsSuccess.Should().BeTrue();
        Guid id = processo.Etapas.Single().Id;
        Result resultado = await ExecutarComRelogioFixo(processo, Entrada(id) with { CondicaoDoPublico = Condicao("MODALIDADE", "AC") });
        resultado.IsSuccess.Should().BeTrue();
        processo.Etapas.Single().Id.Should().Be(id);
        processo.Etapas.Single().CondicaoDoPublico!.Clausulas.Single().Condicoes.Single().Dado.Should().Be("MODALIDADE");
    }

    [Fact]
    public async Task Handle_CondicaoAusente_RecusaEMantemCondicao()
    {
        ProcessoSeletivo processo = ProcessoSemEtapas();
        (await ExecutarComRelogioFixo(processo, Entrada() with { CondicaoDoPublico = Condicao("COR_RACA", "PARDA") })).IsSuccess.Should().BeTrue();
        Guid id = processo.Etapas.Single().Id;
        Result resultado = await ExecutarComRelogioFixo(processo, Entrada(id) with { CondicaoDoPublico = null });
        resultado.Errors.Should().ContainSingle(erro => erro.Field == "etapas[0].condicaoDoPublico" &&
            erro.Error.Code == "Etapa.CondicaoDoPublicoObrigatoria");
        EtapaProcesso etapa = processo.Etapas.Single();
        etapa.CondicaoDoPublico!.Clausulas.Single().Condicoes.Single().Dado.Should().Be("COR_RACA");
    }

    [Fact]
    public async Task Handle_CondicaoVazia_RecusaUmaVezNoCampo()
    {
        ProcessoSeletivo processo = ProcessoSemEtapas();
        Result resultado = await ExecutarComRelogioFixo(processo, Entrada() with { CondicaoDoPublico = [] });

        resultado.Errors.Where(erro => erro.Field == "etapas[0].condicaoDoPublico")
            .Should().ContainSingle().Which.Error.Code.Should().Be("Etapa.CondicaoDoPublicoObrigatoria");
    }
    [Fact]
    public void Conferir_CondicaoInvalidaENomeAusente_AcumulaAsRecusas()
    {
        EtapaProcessoInput entrada = Entrada() with
        {
            Nome = null,
            CondicaoDoPublico = [[new("COR_RACA", "INVALIDO", JsonSerializer.SerializeToElement("PARDA"))]],
        };
        Result resultado = EscritaDasEtapasDoProcesso.Conferir([entrada]);
        resultado.Errors.Should().Contain(erro => erro.Field == "etapas[0].nome");
        resultado.Errors.Should().Contain(erro => erro.Field!.Contains("condicaoDoPublico", StringComparison.Ordinal));
    }

}
