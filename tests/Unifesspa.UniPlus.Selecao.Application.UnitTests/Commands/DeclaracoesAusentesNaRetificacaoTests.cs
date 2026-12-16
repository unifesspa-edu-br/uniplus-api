namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.ExportacaoDaVersaoPublicada;
using Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class DeclaracoesAusentesNaRetificacaoTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Retificar_DeclaracoesAusentesNaVersaoPublicado_ExigeApenasNaFaseNaoIniciada(bool iniciada)
    {
        CenarioDeRetificacaoPublicada cenario = CriarCenario(iniciada);

        (Result resultado, _) = await cenario.RetificarAsync();

        (string? Field, string Code)[] recusas = resultado.Errors.Where(static e => e.Error.Code is "Banca.ModalidadeDaConvocacaoObrigatoria" or "Etapa.CondicaoDoPublicoObrigatoria")
            .Select(static e => (e.Field, e.Error.Code)).ToArray();
        if (iniciada)
            recusas.Should().BeEmpty();
        else
            recusas.Should().Contain(("/cronograma/fases/0/bancasRequeridas/0/modalidadesDaConvocacao", "Banca.ModalidadeDaConvocacaoObrigatoria"))
                .And.Contain(("/etapas/1/bancas/0/modalidadesDaConvocacao", "Banca.ModalidadeDaConvocacaoObrigatoria"))
                .And.Contain(("/etapas/1/condicaoDoPublico", "Etapa.CondicaoDoPublicoObrigatoria"));
    }
    [Fact]
    public async Task PainelDoRascunho_FaseIniciadaComAusencia_MostraUmaVezComoMantida()
    {
        CenarioDeRetificacaoPublicada cenario = CriarCenario(iniciada: true);
        ProcessoSeletivo processo = cenario.Processo;
        DateTimeOffset agora = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
        PrimeiraPublicacaoDoRascunho origem = new(new InstanteDoComando(agora, DateOnly.FromDateTime(agora.DateTime)),
            processo.Declaracao().Origem, [], processo.Declaracao().Coleta.OpcoesDosDados);

        ConformidadeProcessoSeletivoDto painel = await cenario.Servicos.Avaliacao()
            .AvaliarAntesDaPrimeiraPublicacaoAsync(processo, origem, CancellationToken.None);

        painel.Itens.Where(static item => item.Mensagem.Contains("mantida ausente", StringComparison.Ordinal))
            .Should().ContainSingle().Which.Ok.Should().BeTrue();
    }

    [Fact]
    public async Task Analisar_VersaoHistoricaComFaseIniciada_MostraDeclaracoesMantidasAusentes()
    {
        CenarioDeRetificacaoPublicada cenario = CriarCenario(iniciada: true);
        ServicosDoCongelamentoDeTeste servicos = cenario.Servicos;
        servicos.Repositorio.ObterComConfiguracaoAsync(cenario.Processo.Id, Arg.Any<CancellationToken>()).Returns(cenario.Processo);
        Result<AnaliseDaRetificacaoDto> resultado = await CriarAnalise(servicos).AnalisarAsync(
            new(cenario.Processo.Id, PrecondicaoIfMatch.Curinga, JsonSerializer.SerializeToElement(new { }), null, null, null, null), CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.DeclaracoesMantidasAusentes.Should().Contain(item => item.Codigo.StartsWith("etapa_publico_mantido_ausente:", StringComparison.Ordinal) && item.Ok)
            .And.Contain(item => item.Codigo.Contains("banca", StringComparison.Ordinal) && item.Ok);
    }

    private static AnaliseDaRetificacao CriarAnalise(ServicosDoCongelamentoDeTeste servicos)
    {
        IProjecaoDaVersaoPublicada projecao = Substitute.For<IProjecaoDaVersaoPublicada>();
        projecao.Projetar(Arg.Any<VersaoPublicada>()).Returns(Result<JsonObject>.Success(new JsonObject()));
        servicos.Comparacao = new ComparacaoComAVersaoBase(projecao, ServicosDoCongelamentoDeTeste.EsquemaVazio());
        IVerificadorDeAcesso verificador = Substitute.For<IVerificadorDeAcesso>();
        verificador.ExigirAsync(default!, default, default).ReturnsForAnyArgs(ResultadoDoAcesso.Permitido);
        ConferenciaDaAnaliseDaRetificacao conferencia = new(servicos.Comparacao, servicos.LeituraDoInstante(), servicos.AtoEDocumento(),
            servicos.Repositorio, servicos.Aplicacao(), servicos.Conferencia());
        return new(servicos.Repositorio, verificador, servicos.UnitOfWork, servicos.LeituraDoPedido(ServicosDoCongelamentoDeTeste.EsquemaVazio()), servicos.LeituraDaBase(), conferencia);
    }

    private static CenarioDeRetificacaoPublicada CriarCenario(bool iniciada)
    {
        BancaRequerida banca = BancaRequerida.Criar(ChaveLocal.Criar("primeira").Value,
            TiposDeBancaCopiadosDeTeste.Com(TipoDeBanca.AnaliseDocumental, PapelDaBanca.AvaliaOMerito, exigeDuasOuMaisBancas: false), [], BancasDeTeste.Regra());
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo", [banca], out _);
        EtapaProcesso etapa = FalhaDeLeituraERecusasEstruturaisTests.AcrescentarEtapa(processo);
        VersaoConfiguracao versao = PublicacaoDeTeste.Publicar(processo);
        foreach (IdentidadeDaBanca identidade in processo.IdentidadesDasBancas)
            identidade.ConciliarDeclaracao(new(identidade.Chave, null, []));
        etapa.DefinirCondicaoDoPublico(null);
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.DaVersaoPublicada(processo, versao);
        cenario.ComConfiguracaoPublicadaDoProcesso();
        if (iniciada) MarcarIniciada(cenario, processo.CronogramaFases.Single());
        return cenario;
    }

    private static void MarcarIniciada(CenarioDeRetificacaoPublicada cenario, FaseCronograma fase) =>
        cenario.Servicos.LeitorDeFasesIniciadas.ObterAsync(Arg.Any<Guid>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(new FasesIniciadas([new(fase.TipoFaseOrigemId, fase.UnidadeResponsavel?.OrigemId)]));

}
