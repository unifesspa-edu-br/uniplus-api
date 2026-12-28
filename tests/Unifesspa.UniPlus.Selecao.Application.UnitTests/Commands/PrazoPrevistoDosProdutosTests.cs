namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CenarioDaPublicacaoDoProdutoDoEdital;

public sealed class PrazoPrevistoDosProdutosTests
{
    private readonly CenarioDaPublicacaoDoProdutoDoEdital _cenario = new();

    [Fact]
    public async Task Consultar_PreliminarComRecurso_MostraOPrazoDaPublicacao()
    {
        (ProdutoDaFase preliminar, _) = _cenario.ParComRecurso(new DateOnly(2027, 12, 31));
        List<PrazoDeRecurso> gravados = [];
        _cenario.Prazos.Adicionar(Arg.Do<PrazoDeRecurso>(gravados.Add));

        PrazoPrevistoDoRecursoDto? previsto = (await _cenario.Recursos.ItemNaLista(preliminar.Id)).PrazoPrevistoDoRecurso;
        (Result<AtoPublicadoDto> resposta, _) = await _cenario.Publicar(_cenario.Comando(preliminar.Id));

        resposta.IsSuccess.Should().BeTrue();
        previsto.Should().NotBeNull();
        previsto!.Inicio.Should().Be(gravados.Should().ContainSingle().Subject.InicioDaAdmissao);
        previsto.Fim.Should().Be(gravados.Single().FimExclusivo);
    }

    [Fact]
    public async Task Consultar_PreliminarSemRecurso_NaoMostraPrazo()
    {
        (ProdutoDaFase preliminar, _) = _cenario.ParNaMesmaFase();

        (await _cenario.Recursos.ItemNaLista(preliminar.Id)).PrazoPrevistoDoRecurso.Should().BeNull();
    }

    [Fact]
    public async Task Consultar_Definitivo_NaoMostraPrazo()
    {
        (_, ProdutoDaFase definitivo) = _cenario.ParComRecurso(new DateOnly(2027, 12, 31));

        (await _cenario.Recursos.ItemNaLista(definitivo.Id)).PrazoPrevistoDoRecurso.Should().BeNull();
    }

    [Fact]
    public async Task Consultar_PreliminarDaEtapaComRecurso_MostraPrazo()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = _cenario.ParComRecurso(new DateOnly(2027, 12, 31));
        EtapaProcesso etapa = CenarioDosProdutosPrevistos.Etapa("Prova", CenarioDosRecursosContraOsItens.CodigoDaHomologacao);
        ProdutoDaEtapa produto = ProdutoDaEtapa.Criar(Materia, Unifesspa.UniPlus.Selecao.Domain.Enums.PapelDaPublicacaoPrevista.Preliminar);
        etapa.DefinirProdutos([produto]).IsSuccess.Should().BeTrue();
        etapa.DefinirRecursos([RecursoDaEtapa.Criar(RegrasDoCatalogoDeTeste.PrazoContadoDaPublicacaoDoAto.Referencia(),
            ParametrosDoRecursoDeTeste.Declarados(), produto.Id).Value!]).IsSuccess.Should().BeTrue();
        _cenario.EtapasComItens.Add(etapa);
        _cenario.Cronograma(_cenario.Recursos.FaseComRecurso(preliminar, definitivo));

        ProdutosPrevistosDoProcessoDto lista = (await _cenario.Recursos.Listar()).Value!;

        lista.Fases.Single().Etapas.Single().Produtos.Single().PrazoPrevistoDoRecurso!.Inicio.Should().Be(Agora);
    }

    [Fact]
    public async Task Consultar_PreliminarPublicado_NaoMostraPrazoPrevisto()
    {
        (ProdutoDaFase preliminar, _) = _cenario.ParComRecurso(new DateOnly(2027, 12, 31));
        _cenario.Publicado(Materia, preliminar.Id);

        (await _cenario.Recursos.ItemNaLista(preliminar.Id)).PrazoPrevistoDoRecurso.Should().BeNull();
    }

    [Fact]
    public async Task Consultar_CalendarioSemCobertura_NaoMostraPrazo()
    {
        (ProdutoDaFase preliminar, _) = _cenario.ParComRecurso(DataDoAto);

        (await _cenario.Recursos.ItemNaLista(preliminar.Id)).PrazoPrevistoDoRecurso.Should().BeNull();
    }

    [Fact]
    public async Task Publicar_AntesDoInicioDaFase_Aceita()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = _cenario.ParComRecurso(new DateOnly(2027, 12, 31));
        _cenario.Cronograma(ComInicioPosterior(_cenario.Recursos.FaseComRecurso(preliminar, definitivo)));

        (Result<AtoPublicadoDto> resposta, _) = await _cenario.Publicar(_cenario.Comando(preliminar.Id));

        resposta.IsSuccess.Should().BeTrue();
    }

    private static FaseCronograma ComInicioPosterior(FaseCronograma fase) => FaseCronograma.Reidratar(
        fase.Chave, fase.Id,
        OrigensDoTipoDeFaseDeTeste.Da(fase.TipoFaseOrigemId, fase.Codigo, fase.OrigemData, fase.AgrupaEtapas,
            fase.PermitePedidoDeReenvio, fase.ColetaInscricao, fase.ColetaSolicitacaoIsencao),
        new DecisoesDeCronogramaDaFase(fase.Ordem, Agora.AddDays(1), Agora.AddDays(10), fase.UnidadeResponsavel),
        new PublicacoesDaFase([.. fase.Produtos], fase.RegraRecurso), [.. fase.BancasRequeridas]);
}
