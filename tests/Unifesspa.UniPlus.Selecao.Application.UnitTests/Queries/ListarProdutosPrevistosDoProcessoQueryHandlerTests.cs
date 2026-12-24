namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Contracts;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CenarioDosProdutosPrevistos;

/// <summary>
/// A consulta dos itens que o edital vigente declara publicar cruza o cronograma congelado com o
/// registro dos atos do processo e diz, de cada item, a situação e se ele pode sair agora.
/// </summary>
public sealed class ListarProdutosPrevistosDoProcessoQueryHandlerTests
{
    private readonly CenarioDosProdutosPrevistos _cenario = new();

    [Fact(DisplayName = "A consulta mostra a política de divulgação que a versão congelou, e o piso quando ela não declarou")]
    public async Task Consultar_ExibeAPoliticaDeDivulgacaoDaVersao()
    {
        (ProdutoDaFase preliminar, _) = Par();
        ConfiguracaoDivulgacao ampliada = ConfiguracaoDivulgacao.Criar(
            [ConfiguracaoDivulgacao.NumeroInscricao, ConfiguracaoDivulgacao.Nome], "Lista nominal exigida pelo edital").Value!;

        _cenario.Cronograma([Fase("HOMOLOGACAO_INSCRICOES", 1, preliminar)], divulgacao: ampliada);
        (await _cenario.Consultar()).Value!.PoliticaDeDivulgacao.CamposPublicos
            .Should().BeEquivalentTo([ConfiguracaoDivulgacao.NumeroInscricao, ConfiguracaoDivulgacao.Nome]);

        _cenario.Cronograma([Fase("HOMOLOGACAO_INSCRICOES", 1, preliminar)]);
        (await _cenario.Consultar()).Value!.PoliticaDeDivulgacao.CamposPublicos
            .Should().Equal(ConfiguracaoDivulgacao.NumeroInscricao);
    }

    [Fact(DisplayName = "Só o resultado, preliminar ou definitivo, da fase que decide a classificação tem cálculo")]
    public async Task Consultar_DizQueItemDecideAClassificacao()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = Par();
        ProdutoDaFase semPapel = ProdutoDaFase.Criar(OutraMateria, null);
        (ProdutoDaFase deOutraFase, _) = Par();
        _cenario.Cronograma(
        [
            FaseComTiposDeDecisaoBuilder.Reconstituir(Fase("CLASSIFICACAO", 1, preliminar, definitivo, semPapel), ["CLASSIFICACAO"]),
            Fase("HOMOLOGACAO_INSCRICOES", 2, deOutraFase),
        ]);

        ProdutoPrevistoDto[] produtos = [.. (await _cenario.Consultar()).Value!.Fases.SelectMany(static fase => fase.Produtos)];

        produtos.Where(static produto => produto.DecideClassificacao).Select(static produto => produto.Id).Should().BeEquivalentTo([preliminar.Id, definitivo.Id]);
        produtos.Should().HaveCount(4);
    }

    [Fact(DisplayName = "Preliminar e definitivo da mesma matéria vêm abertos, e o definitivo diz que espera o preliminar")]
    public async Task Handle_PreliminarEDefinitivoAbertos_DefinitivoNaoPodeSair()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = Par();
        _cenario.Cronograma([Fase("INSCRICAO", 1, preliminar, definitivo)]);

        Result<ProdutosPrevistosDoProcessoDto> resultado = await _cenario.Consultar();

        ProdutoPrevistoDto[] produtos = [.. resultado.Value!.Fases.Single().Produtos];
        produtos.Select(p => p.Situacao.Codigo).Should().AllBeEquivalentTo("ABERTO");
        produtos.Single(p => p.Id == preliminar.Id).PodePublicar.Should().BeTrue();
        produtos.Select(p => p.Papel!.Codigo).Should().BeEquivalentTo("PRELIMINAR", "DEFINITIVO");
        ProdutoPrevistoDto doDefinitivo = produtos.Single(p => p.Id == definitivo.Id);
        doDefinitivo.PodePublicar.Should().BeFalse();
        doDefinitivo.Impedimento!.Motivo.Codigo.Should().Be("PRELIMINAR_NAO_PUBLICADO");
        doDefinitivo.Impedimento.Mensagem.Should().NotBeNullOrWhiteSpace();
    }

    [Fact(DisplayName = "O item publicado continua publicado quando a versão seguinte o declara com produtos de Id novo, em outra ordem")]
    public async Task Handle_ProdutosRecriadosEmOutraOrdem_ItemSegueDePublicado()
    {
        Guid origem = Guid.CreateVersion7();
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = Par();
        _cenario.Cronograma([FaseDeOrigem(origem, "INSCRICAO", 1, preliminar, definitivo)]);
        AtoDoProcesso ato = _cenario.Publicar(Materia, preliminar.Id);
        (ProdutoDaFase preliminarRecriado, ProdutoDaFase definitivoRecriado) = Par();
        _cenario.Cronograma([Fase("HOMOLOGACAO_INSCRICOES", 1), FaseDeOrigem(origem, "INSCRICAO", 2, preliminarRecriado, definitivoRecriado)]);

        ProdutoPrevistoDto doPreliminar = await _cenario.ItemDaFase(preliminarRecriado.Id);
        ProdutoPrevistoDto doDefinitivo = await _cenario.ItemDaFase(definitivoRecriado.Id);

        doPreliminar.Situacao.Codigo.Should().Be("PUBLICADO");
        doPreliminar.Ato!.Id.Should().Be(ato.Id);
        doPreliminar.Impedimento!.Motivo.Codigo.Should().Be("JA_PUBLICADO");
        doDefinitivo.PodePublicar.Should().BeTrue("o preliminar da matéria já saiu, ainda que o produto dele tenha Id novo");
    }

    [Fact(DisplayName = "Publicado o preliminar, ele aparece com ato e documento e o definitivo passa a poder sair")]
    public async Task Handle_PreliminarPublicado_LiberaODefinitivo()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = Par();
        _cenario.Cronograma([Fase("INSCRICAO", 1, preliminar, definitivo)]);
        AtoDoProcesso ato = _cenario.Publicar(Materia, preliminar.Id);
        ProdutoPrevistoDto doPreliminar = await _cenario.ItemDaFase(preliminar.Id);
        ProdutoPrevistoDto doDefinitivo = await _cenario.ItemDaFase(definitivo.Id);
        doPreliminar.Situacao.Codigo.Should().Be("PUBLICADO");
        doPreliminar.Ato!.Id.Should().Be(ato.Id);
        doPreliminar.Ato.Numero.Should().Be("5/2027");
        doPreliminar.Ato.DocumentoPrincipal.NomeArquivo.Should().Be("lista.pdf");
        doPreliminar.PodePublicar.Should().BeFalse();
        doPreliminar.Impedimento!.Motivo.Codigo.Should().Be("JA_PUBLICADO");
    }

    [Fact(DisplayName = "O preliminar de outra matéria não libera o definitivo")]
    public async Task Handle_PreliminarDeOutraMateria_NaoLibera()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = Par();
        (ProdutoDaFase outroPreliminar, ProdutoDaFase outroDefinitivo) = Par(OutraMateria);
        _cenario.Cronograma([Fase("INSCRICAO", 1, preliminar, definitivo, outroPreliminar, outroDefinitivo)]);
        _cenario.Publicar(OutraMateria, outroPreliminar.Id);

        (await _cenario.ItemDaFase(definitivo.Id)).Impedimento!.Motivo.Codigo.Should().Be("PRELIMINAR_NAO_PUBLICADO");
        (await _cenario.ItemDaFase(outroDefinitivo.Id)).PodePublicar.Should().BeTrue();
    }

    [Fact(DisplayName = "O definitivo não espera o preliminar de outra fase")]
    public async Task Handle_PreliminarDeOutraFase_NaoEhEsperado()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = Par();
        ProdutoDaFase definitivoDaOutraFase = ProdutoDaFase.Criar(Materia, PapelDaPublicacaoPrevista.Definitivo);
        _cenario.Cronograma([Fase("INSCRICAO", 1, preliminar, definitivo), Fase("ISENCAO", 2, definitivoDaOutraFase)]);
        _cenario.Publicar(Materia, preliminar.Id);

        // Sem preliminar declarado na própria fase, o definitivo não espera nada.
        (await _cenario.ItemDaFase(definitivoDaOutraFase.Id)).PodePublicar.Should().BeTrue();
        (await _cenario.ItemDaFase(definitivo.Id)).PodePublicar.Should().BeTrue();
    }

    [Fact(DisplayName = "O definitivo da fase espera o preliminar do mesmo tipo de ato da própria fase, e não o de outro tipo")]
    public async Task Handle_CicloNaPropriaFase_DefinitivoEsperaOPreliminarDoMesmoTipo()
    {
        ProdutoDaFase preliminar = ProdutoDaFase.Criar(Materia, PapelDaPublicacaoPrevista.Preliminar);
        ProdutoDaFase preliminarOutroTipo = ProdutoDaFase.Criar(OutraMateria, PapelDaPublicacaoPrevista.Preliminar);
        ProdutoDaFase definitivo = ProdutoDaFase.Criar(Materia, PapelDaPublicacaoPrevista.Definitivo);
        _cenario.Cronograma([Fase("AVALIACAO", 1, preliminar, preliminarOutroTipo, definitivo)]);

        (await _cenario.ItemDaFase(definitivo.Id)).Impedimento!.Motivo.Codigo.Should().Be("PRELIMINAR_NAO_PUBLICADO");

        _cenario.Publicar(OutraMateria, preliminarOutroTipo.Id);
        (await _cenario.ItemDaFase(definitivo.Id)).Impedimento!.Motivo.Codigo.Should().Be(
            "PRELIMINAR_NAO_PUBLICADO", "o preliminar de outro tipo de ato não libera o definitivo");

        _cenario.Publicar(Materia, preliminar.Id);
        (await _cenario.ItemDaFase(definitivo.Id)).PodePublicar.Should().BeTrue();
    }

    [Fact(DisplayName = "O preliminar de uma fase não é esperado pelo definitivo do mesmo tipo de outra fase")]
    public async Task Handle_PreliminarDeOutraFaseDoMesmoTipo_NaoEhEsperado()
    {
        ProdutoDaFase preliminar = ProdutoDaFase.Criar(Materia, PapelDaPublicacaoPrevista.Preliminar);
        ProdutoDaFase definitivo = ProdutoDaFase.Criar(Materia, PapelDaPublicacaoPrevista.Definitivo);
        _cenario.Cronograma([Fase("PROVA", 1, preliminar), Fase("RESULTADO", 2, definitivo)]);

        (await _cenario.ItemDaFase(definitivo.Id)).PodePublicar.Should().BeTrue();
    }

    [Fact(DisplayName = "A correção de uma lista publicada entra na cadeia e não substitui a primeira publicação")]
    public async Task Handle_Correcao_EntraNaCadeiaDoProduto()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = Par();
        _cenario.Cronograma([Fase("INSCRICAO", 1, preliminar, definitivo)]);
        AtoDoProcesso primeira = _cenario.Publicar(Materia, preliminar.Id);
        AtoDoProcesso errata = _cenario.Publicar("ERRATA", null, corrige: primeira.Id);
        AtoDoProcesso retificacao = _cenario.Publicar("RETIFICACAO", null, corrige: errata.Id);

        ProdutoPrevistoDto doPreliminar = await _cenario.ItemDaFase(preliminar.Id);

        doPreliminar.Ato!.Id.Should().Be(primeira.Id);
        doPreliminar.Situacao.Codigo.Should().Be("PUBLICADO");
        doPreliminar.Correcoes.Select(c => c.Id).Should().Equal(errata.Id, retificacao.Id);
    }

    [Fact(DisplayName = "Os itens de etapa vêm sob a fase da etapa, e a etapa sem fase vem à parte")]
    public async Task Handle_ProdutosDeEtapa_AgrupadosSobAFase()
    {
        ProdutoDaEtapa gabarito = ProdutoDaEtapa.Criar(Materia, PapelDaPublicacaoPrevista.Preliminar);
        ProdutoDaEtapa semFase = ProdutoDaEtapa.Criar(OutraMateria, null);
        ProdutoDaFase daFase = ProdutoDaFase.Criar(OutraMateria, null);
        _cenario.Cronograma(
            [Fase("AVALIACAO", 1, daFase), Fase("RESULTADO", 2)],
            [Etapa("Prova objetiva", "AVALIACAO", gabarito), Etapa("Entrevista", null, semFase)]);
        Result<ProdutosPrevistosDoProcessoDto> resultado = await _cenario.Consultar();

        ConferirProdutosAgrupados(resultado.Value!, daFase, gabarito, semFase);
    }

    private static void ConferirProdutosAgrupados(
        ProdutosPrevistosDoProcessoDto resultado, ProdutoDaFase daFase, ProdutoDaEtapa gabarito, ProdutoDaEtapa semFase)
    {
        FaseComProdutosPrevistosDto avaliacao = resultado.Fases.Single(f => f.Codigo == "AVALIACAO");
        avaliacao.Produtos.Select(p => p.Id).Should().Equal(daFase.Id);
        avaliacao.Etapas.Single().Nome.Should().Be("Prova objetiva");
        avaliacao.Etapas.Single().Produtos.Single().Id.Should().Be(gabarito.Id);
        resultado.Fases.Single(f => f.Codigo == "RESULTADO").Etapas.Should().BeEmpty();
        resultado.EtapasSemFase.Single().Produtos.Single().Id.Should().Be(semFase.Id);
    }

    [Fact(DisplayName = "Tipo de ato sem versão vigente no catálogo impede a publicação")]
    public async Task Handle_TipoNaoVigente_Impede()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = Par();
        _cenario.NomesDasCopias[Materia] = "Resultado da homologação";
        _cenario.Cronograma([Fase("INSCRICAO", 1, preliminar, definitivo)]);
        _cenario.TiposVigentes();

        ProdutoPrevistoDto doPreliminar = await _cenario.ItemDaFase(preliminar.Id);

        doPreliminar.PodePublicar.Should().BeFalse();
        doPreliminar.Impedimento!.Motivo.Codigo.Should().Be("TIPO_DE_ATO_NAO_VIGENTE");
        doPreliminar.Impedimento.Mensagem.Should().Be("O tipo de ato 'Resultado da homologação' não tem versão vigente no catálogo de Publicações.");
        doPreliminar.TipoNome.Should().Be("Resultado da homologação");
    }

    [Fact(DisplayName = "O nome do tipo no item é o da cópia guardada na versão publicada, ainda que o catálogo vigente o chame de outro nome")]
    public async Task Handle_CatalogoMudouONome_ItemUsaONomeDaCopia()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = Par();
        _cenario.NomesDasCopias[Materia] = "Resultado da homologação";
        _cenario.Cronograma([Fase("INSCRICAO", 1, preliminar, definitivo)]);

        ProdutoPrevistoDto item = await _cenario.ItemDaFase(preliminar.Id);

        item.TipoNome.Should().Be("Resultado da homologação").And.NotBe($"Nome de {Materia}");
        item.Impedimento.Should().BeNull();
    }

    [Fact(DisplayName = "Duas versões vigentes do mesmo tipo no catálogo não derrubam a consulta")]
    public async Task Handle_TipoComDuasVersoesVigentes_NaoFalha()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = Par();
        _cenario.Cronograma([Fase("INSCRICAO", 1, preliminar, definitivo)]);
        _cenario.Tipos.ListarVigentesAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns([
                new TipoAtoPublicadoView(Materia, "Primeira versão", false, true, false, true),
                new TipoAtoPublicadoView(Materia, "Segunda versão", false, true, false, true),
            ]);

        (await _cenario.ItemDaFase(preliminar.Id)).PodePublicar.Should().BeTrue();
    }

    [Fact(DisplayName = "Processo sem versão vigente devolve a recusa nomeada, e processo inexistente devolve não encontrado")]
    public async Task Handle_SemVersaoVigente_DistingueDeInexistente()
    {
        Result<ProdutosPrevistosDoProcessoDto> semVersao = await _cenario.Consultar();
        _cenario.Processos.ExisteAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>()).Returns(false);
        Result<ProdutosPrevistosDoProcessoDto> inexistente = await _cenario.Consultar();

        semVersao.Error!.Code.Should().Be("Snapshot.VigenteAusente");
        inexistente.Error!.Code.Should().Be("ProcessoSeletivo.NaoEncontrado");
    }

    [Fact(DisplayName = "A resposta traz o nome do processo, e o processo sem nome gravado é dado como não encontrado")]
    public async Task Handle_NomeDoProcesso()
    {
        _cenario.Cronograma([Fase("INSCRICAO", 1, ProdutoDaFase.Criar(Materia, PapelDaPublicacaoPrevista.Preliminar))]);

        (await _cenario.Consultar()).Value!.NomeDoProcesso.Should().Be(CenarioDosProdutosPrevistos.NomeDoProcesso);
        _cenario.Processos.ObterNomeAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>()).Returns((string?)null);
        (await _cenario.Consultar()).Error!.Code.Should().Be("ProcessoSeletivo.NaoEncontrado");
    }

    [Fact(DisplayName = "Documentos previstos incluem correção e substituição da divulgação")]
    public async Task Handle_DivulgacaoComCorrecaoESubstituicao_DocumentosPrevistosIncluemRelacoes()
    {
        (ProdutoDaFase preliminar, _) = Par();
        _cenario.Cronograma([Fase("INSCRICAO", 1, preliminar)]);
        AtoDoProcesso ato = _cenario.Publicar(Materia, preliminar.Id);
        CertameDivulgado divulgado = CertameDivulgadoDeTeste.Divulgado(_cenario.ProcessoId, CertameDivulgadoDeTeste.Projecao(_cenario.ProcessoId));
        divulgado.AbrirEntradaDoAto(new(ato.Id, 1, "Resultado", null, null, null, new DateOnly(2026, 12, 10)));
        divulgado.AbrirEntradaDoAto(new(Guid.CreateVersion7(), null, "Errata", null, ato.Id, null, new DateOnly(2026, 12, 10)));
        divulgado.AbrirEntradaDoAto(new(Guid.CreateVersion7(), null, "Resultado", null, null, ato.Id, new DateOnly(2026, 12, 10)));
        _cenario.Certames.ObterParaLeituraAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>()).Returns(divulgado);
        AtoDoProcessoDto resultado = (await _cenario.ItemDaFase(preliminar.Id)).Ato!;
        AtoDivulgado entrada = divulgado.AtosDivulgados.Single(a => a.AtoId == ato.Id);
        resultado.CorrigidaPor.Should().BeEquivalentTo(new { entrada.CorrigidaPor!.AtoId, entrada.CorrigidaPor.TipoNome, entrada.CorrigidaPor.Numero, Natureza = new { Codigo = "ERRATA", Rotulo = "Errata" } });
        entrada.SubstituidaPor.Should().NotBeNull();
        resultado.SubstituidaPor.Should().BeEquivalentTo(entrada.SubstituidaPor);
        await _cenario.Certames.Received(1).ObterParaLeituraAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>());
    }

}
