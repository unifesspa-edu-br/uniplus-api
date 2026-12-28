namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CenarioDaPublicacaoDoProdutoDoEdital;

/// <summary>Os prazos de recurso do processo, as versões de cada data e a lista dos itens a publicar.</summary>
internal sealed class CenarioDosRecursosContraOsItens
{
    private readonly CenarioDaPublicacaoDoProdutoDoEdital _publicacao;
    private readonly Guid _origemDaHomologacao = Guid.CreateVersion7();
    private readonly List<PrazoDeRecurso> _prazosGravados = [];
    private readonly Dictionary<Guid, int> _semDecisao = [];
    private readonly IJulgamentosDeRecurso _julgamentos = Substitute.For<IJulgamentosDeRecurso>();

    internal const string CodigoDaHomologacao = "HOMOLOGACAO_INSCRICOES";

    internal CenarioDosRecursosContraOsItens(CenarioDaPublicacaoDoProdutoDoEdital publicacao)
    {
        _publicacao = publicacao;
        publicacao.Prazos.ListarDoProcessoAsync(publicacao.ProcessoId, Arg.Any<CancellationToken>()).Returns(_ => _prazosGravados.ToList());
        _julgamentos.ContarRecursosSemDecisaoPorPrazoAsync(publicacao.ProcessoId, Arg.Any<CancellationToken>()).Returns(_ => _semDecisao);
        publicacao.Tipos.ListarVigentesAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns([new TipoAtoPublicadoView(Materia, "Resultado da homologação", false, false, false, true)]);
    }

    /// <summary>A fase com recurso contra o preliminar, sempre da mesma origem: o item é o mesmo entre versões.</summary>
    internal FaseCronograma FaseComRecurso(ProdutoDaFase preliminar, ProdutoDaFase definitivo, string codigoDaFase = CodigoDaHomologacao) =>
        FaseDe(
            codigoDaFase, _origemDaHomologacao,
            RegraRecursoFase.Criar(
                RegrasDoCatalogoDeTeste.PrazoContadoDaPublicacaoDoAto.Referencia(), ParametrosDoRecursoDeTeste.Declarados(2m, UnidadePrazo.DiasUteis), preliminar.Id).Value!,
            preliminar, definitivo);

    internal FaseCronograma FaseSemRecurso(ProdutoDaFase preliminar, ProdutoDaFase definitivo) =>
        FaseDe(CodigoDaHomologacao, _origemDaHomologacao, null, preliminar, definitivo);

    internal static FaseCronograma FaseDeOutraOrigem(ProdutoDaFase preliminar, ProdutoDaFase definitivo) =>
        FaseDe(CodigoDaHomologacao, Guid.CreateVersion7(), null, preliminar, definitivo);

    /// <summary>A versão que vigorava quando o ato foi publicado, diferente da vigente hoje.</summary>
    internal VersaoConfiguracao VersaoNaDataDe(AtoDoProcesso ato, FaseCronograma fase)
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("PS 2027 — Medicina");
        VersaoConfiguracao versao = VersaoConfiguracao.Abrir(
            _publicacao.ProcessoId, new DocumentoCongelado([1], Versao, "canonical-json/sha256@v1", new string('b', 64)),
            Guid.CreateVersion7(), "sub", ato.PublicadoEm);
        _publicacao.Processos.ObterVersaoVigenteAsync(_publicacao.ProcessoId, ato.PublicadoEm, Arg.Any<CancellationToken>()).Returns(versao);
        _publicacao.Codecs.Reidratar(versao).Returns(Result<EnvelopeReidratado>.Success(_publicacao.Envelope(processo, [fase])));
        return versao;
    }

    /// <summary>O prazo que a publicação do ato gravou, com o primeiro instante sem recurso.</summary>
    internal PrazoDeRecurso ComPrazo(AtoDoProcesso ato, DateTimeOffset fim)
    {
        PrazoDeRecurso prazo = PrazoDeRecurso.Abrir(
            ato, Guid.CreateVersion7(), new PeriodoDoPrazoDeRecurso(ato.PublicadoEm, ato.PublicadoEm.AddMinutes(1), fim));
        _prazosGravados.Add(prazo);
        return prazo;
    }

    /// <summary>Os recursos apresentados no prazo que ainda esperam julgamento.</summary>
    internal void ComRecursosSemDecisao(PrazoDeRecurso prazo, int quantidade) => _semDecisao[prazo.Id] = quantidade;

    internal Task<Result<ProdutosPrevistosDoProcessoDto>> Listar()
    {
        _publicacao.Processos.ObterNomeAsync(_publicacao.ProcessoId, Arg.Any<CancellationToken>()).Returns("PSR 2027");
        return new ListarProdutosPrevistosDoProcessoQueryHandler(
            new ConfiguracaoVigenteDoProcesso(_publicacao.Processos, _publicacao.Codecs),
            new LeituraDosCiclosDosItens(_publicacao.Atos, new DeclaracoesDeCicloNovoDasVersoes(_publicacao.Processos, _publicacao.Codecs)),
            new LeituraDoQueOsAtosMostram(_publicacao.Documentos, _publicacao.Divulgados), _publicacao.PublicacoesDoCalculo,
            _publicacao.Tipos, RecursoDosItens(),
            new LeituraDoInstanteDoComando(new RelogioFixo(Agora), new ResolvedorFusoDeTeste()))
            .Handle(
                new ListarProdutosPrevistosDoProcessoQuery(_publicacao.ProcessoId),
                new CenarioDoAcessoAsPublicacoes(_publicacao.ProcessoId).QueAcompanhaOProcesso().Servico(),
                _publicacao.Processos,
                new CalculoDoPrazoDeRecurso(new ResolvedorFusoDeTeste()),
                CancellationToken.None);
    }

    internal async Task<ProdutoPrevistoDto> ItemNaLista(Guid produtoId)
    {
        Result<ProdutosPrevistosDoProcessoDto> lista = await Listar();
        lista.IsSuccess.Should().BeTrue();
        return lista.Value!.Fases.SelectMany(static fase => fase.Produtos).Single(produto => produto.Id == produtoId);
    }

    internal RecursoContraOsItensPrevistos RecursoDosItens() =>
        new(
            _publicacao.Prazos, new ConfiguracaoVigenteDoProcesso(_publicacao.Processos, _publicacao.Codecs),
            new([new DecisoesDaPessoaNaClassificacao(Substitute.For<IResultadoDaPessoaNaClassificacao>(), _publicacao.Atos)]), _julgamentos);

    private static FaseCronograma FaseDe(string codigo, Guid origem, RegraRecursoFase? recurso, params ProdutoDaFase[] produtos) =>
        FaseDaOrigem(origem, codigo, 1, recurso, produtos);
}
