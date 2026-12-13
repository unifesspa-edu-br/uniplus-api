namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.PublicacaoDeTeste;

public sealed class RetificacaoComPartesIncluidasTests
{
    private const string Base = """{"cronograma":{"fases":[{"chave":"fase","inicio":"2026-01-01T00:00:00Z","fim":"2026-01-31T00:00:00Z"}]},"etapas":[{"chave":"etapa"}]}""";
    private const string Enviado = """{"cronograma":{"fases":[{"chave":"nova","tipoFaseCodigo":"NOVA","unidadeResponsavelCodigo":"CEPS","inicio":"2027-01-01T00:00:00Z","fim":"2027-01-10T00:00:00Z"},{"chave":"fase","inicio":"2026-01-01T00:00:00Z","fim":"2026-01-31T00:00:00Z"}]},"etapas":[{"chave":"nova_etapa","nome":"Prova","tipoEtapaCodigo":"PROVA","faseChave":"nova","carater":"CLASSIFICATORIA","peso":1,"notaMaxima":10,"formaDeAvaliacao":"OBJETIVA"},{"chave":"etapa"}]}""";

    [Fact]
    public async Task Retificar_FaseEEtapaNovas_AcrescentaAoFim()
    {
        CenarioDeRetificacaoPublicada cenario = Cenario();
        ConfigurarTipos(cenario);
        FaseCronograma fase = cenario.Processo.CronogramaFases.Single();
        EtapaProcesso etapa = cenario.Processo.Etapas.Single();
        (Guid Id, int Ordem) faseAntes = (fase.Id, fase.Ordem);
        (Guid Id, int Ordem) etapaAntes = (etapa.Id, etapa.Ordem);
        (Result resposta, _) = await RetificarAsync(cenario, Enviado);
        resposta.IsSuccess.Should().BeTrue(string.Join(", ", resposta.Errors.Select(e => e.Error.Message)));
        cenario.Processo.CronogramaFases.OrderBy(f => f.Ordem).Select(f => f.Chave.Valor).Should().Equal("fase", "nova");
        (fase.Id, fase.Ordem).Should().Be(faseAntes);
        (etapa.Id, etapa.Ordem).Should().Be(etapaAntes);
        cenario.Processo.Etapas.OrderBy(e => e.Ordem).Select(e => e.Chave.Valor).Should().Equal("etapa", "nova_etapa");
        await ConferirVersaoSeguinteAsync(cenario);
        cenario.EntradaCanonicalizada.Should().NotBeNull();
    }

    [Fact]
    public async Task Retificar_TipoDaFaseInexistente_RecusaSemGravar()
    {
        CenarioDeRetificacaoPublicada cenario = Cenario();
        (Result resposta, IEnumerable<object> eventos) = await RetificarAsync(cenario, Enviado);
        resposta.IsFailure.Should().BeTrue();
        resposta.Errors.Should().Contain(e => e.Field == "/cronograma/fases/0/tipoFaseCodigo");
        eventos.Should().BeEmpty();
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    private static Task ConferirVersaoSeguinteAsync(CenarioDeRetificacaoPublicada cenario) =>
        cenario.Servicos.Repositorio.Received(1).AdicionarVersaoConfiguracaoAsync(
            Arg.Is<VersaoConfiguracao>(v => v.NumeroVersao == 2), Arg.Any<CancellationToken>());

    private static CenarioDeRetificacaoPublicada Cenario()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado();
        cenario.ComCronogramaPublicado([.. cenario.Processo.CronogramaFases.Select(FasesDoCronogramaDeTeste.CopiaDaFase)]);
        cenario.ComUnidadesVivas(cenario.Processo.CronogramaFases.Single().UnidadeResponsavel!,
            new UnidadeResponsavelSnapshot(CenarioDoRascunho.Ceps.Id, "CEPS", "CEPS", "Centro de Processos Seletivos"));
        return cenario;
    }

    private static void ConfigurarTipos(CenarioDeRetificacaoPublicada cenario)
    {
        cenario.Servicos.CadastrosDaRetificacao.TiposFase.ListarVivasPorCodigosAsync(default!, default).ReturnsForAnyArgs(
            [new TipoFaseView(Guid.CreateVersion7(), "NOVA", "Nova", null, true, false, null, false, false, false, "NO_EDITAL")]);
        cenario.Servicos.CadastrosDaRetificacao.TiposDeEtapa.ListarAtivosPorCodigosAsync(default!, default).ReturnsForAnyArgs(
            [new TipoEtapaView(Guid.CreateVersion7(), "PROVA", "Prova", null, new AvaliacaoDasEtapasView(true, true, false, false, []))]);
    }

    private static Task<(Result Resposta, IEnumerable<object> Eventos)> RetificarAsync(CenarioDeRetificacaoPublicada cenario, string documento) =>
        cenario.Servicos.RetificarAsync(new RetificarProcessoSeletivoCommand(cenario.Processo.Id, PrecondicaoIfMatch.Curinga, documento,
            "Inclusão de fase", new EditalDeclarado("001/2026-R1", null, null, Guid.CreateVersion7(), null), NovoAto()),
            EsquemaDoDocumentoDeTeste.ComFasesEEtapasPorChave(), JsonNode.Parse(Base)!.AsObject());
}
