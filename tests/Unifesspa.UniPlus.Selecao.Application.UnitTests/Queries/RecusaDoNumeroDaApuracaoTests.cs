namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class RecusaDoNumeroDaApuracaoTests
{
    private readonly CenarioDosProdutosPrevistos _cenario = new();
    private readonly DecisoesDeAcessoDeTeste _persona = new("teste", PermissaoSelecao.InscricoesEmitirParecerDeHomologacaoInscricao);

    [Fact]
    public async Task Consultar_FaseSemResultado_LancaExcecaoDeInconsistencia()
    {
        Func<Task> acao = async () => await ConsultarAsync();
        (await acao.Should().ThrowAsync<InvalidOperationException>()).Which.Message
            .Should().Be("A ocorrência da homologação é inconsistente.");
    }

    private async Task<Result<ResultadoDaApuracaoPaginada<ApuracaoDaInscricaoDto>>> ConsultarAsync()
    {
        ProdutoDaFase[] produtos = [];
        FaseCronograma fase = CriarFase(produtos);
        _cenario.Cronograma([fase], []);
        VersaoConfiguracao versao = (await _cenario.Processos.ObterVersaoVigenteAsync(_cenario.ProcessoId, CenarioDosProdutosPrevistos.Agora, CancellationToken.None))!;
        PrepararVersao(versao);
        Guid banca = Guid.NewGuid();
        _persona.DesignadaA(banca);
        AtoAutorizadoDaBanca ato = new(versao.Id, new UnidadeDaFase(fase.Id, DecisoesDeAcessoDeTeste.UnidadeDona), fase.TipoFaseOrigemId,
            VinculosDaBanca.From(fase.Id, banca).Value!);
        ConsultarApuracaoDaHomologacaoQuery query = new(new(_cenario.ProcessoId, fase.TipoFaseOrigemId, Guid.NewGuid(), ato,
            new(null, null, null), new(null, null, 20, PaginationDirection.Next)));
        return await ConsultarApuracaoDaHomologacaoQueryHandler.Handle(query, Servico(), CancellationToken.None);
    }

    private static FaseCronograma CriarFase(ProdutoDaFase[] produtos) => FaseCronograma.Reidratar(
        ChaveLocal.Criar("fase").Value!, Guid.NewGuid(),
        OrigensDoTipoDeFaseDeTeste.Da(Guid.NewGuid(), "HOMOLOGACAO", OrigemDataFase.NoEdital, agrupaEtapas: false,
            permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(1, Inicio: CenarioDosProdutosPrevistos.Agora, Fim: CenarioDosProdutosPrevistos.Agora.AddDays(10), UnidadeResponsavel: UnidadesDeTeste.Ceps),
        new PublicacoesDaFase(produtos, null, RegraDeHomologacao: CenarioDaApuracaoDaHomologacao.Regra()), []);

    private void PrepararVersao(VersaoConfiguracao versao)
    {
        _cenario.Processos.ObterVersaoVigenteAsync(_cenario.ProcessoId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(versao);
        _cenario.Processos.ObterVersaoPorNumeroAsync(_cenario.ProcessoId, versao.NumeroVersao, Arg.Any<CancellationToken>()).Returns(versao);
        _cenario.Processos.ObterVersoesAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>()).Returns([versao]);
        _cenario.Processos.ObterUnidadeENomeAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>())
            .Returns(new UnidadeENomeDoProcesso(DecisoesDeAcessoDeTeste.UnidadeDona, "Processo"));
    }

    private ConsultaDaApuracaoDaHomologacao Servico()
    {
        ConfiguracaoVigenteDoProcesso configuracoes = new(_cenario.Processos, _cenario.Codecs);
        ProjetorDaApuracao projetor = new(new ProjetorDeItens(_persona.Verificador, Substitute.For<IDecisoesDaRequisicao>()),
            new AcessoAsInscricoesExibidas(_persona.Verificador));
        return new(new(configuracoes, new(configuracoes, new(_cenario.Atos, new(_cenario.Processos, _cenario.Codecs))), projetor,
            new(new(new(Substitute.For<IInscricaoRepository>()), new(Substitute.For<IComprovanteDaInscricaoRepository>())), Substitute.For<IApuracaoDaHomologacao>(), Substitute.For<IDecisoesDaHomologacaoRepository>()),
            Substitute.For<IPaginadorEmMemoria>(), new Microsoft.Extensions.Time.Testing.FakeTimeProvider()), projetor);
    }
}
