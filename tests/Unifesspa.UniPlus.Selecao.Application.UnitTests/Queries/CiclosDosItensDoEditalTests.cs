namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O ciclo em que cada item do edital está: o resultado novo exigido por uma retificação só abre ciclo para o item que já
/// saiu, e uma só vez até o novo resultado ser publicado.
/// </summary>
/// <remarks>
/// Os atos montados aqui não passam pelo banco, que é quem dá a ordem de registro: todos ficam com a ordem zero. Uma
/// declaração posterior à publicação tem ordem maior que zero, e uma anterior, menor.
/// </remarks>
public sealed class CiclosDosItensDoEditalTests
{
    private const long OrdemDaPublicacao = 0;
    private const long OrdemPosterior = 1;
    private const long OrdemAnterior = -1;

    private static readonly DateTimeOffset Agora = new(2027, 1, 20, 12, 0, 0, TimeSpan.Zero);

    private readonly IdentidadeDoItemDoEdital _preliminar = UmItem();

    [Fact(DisplayName = "Item que nunca saiu e sem declaração está no ciclo 1, aberto")]
    public void CicloVigenteDe_SemPublicacaoNemDeclaracao_EhOCiclo1Aberto()
    {
        CicloVigenteDoItem ciclo = Ciclos([], []).CicloVigenteDe(OcorrenciaDaPublicacao.DoItem(_preliminar.Chave));

        ciclo.Should().Be(new CicloVigenteDoItem(1, null, null));
    }

    [Fact(DisplayName = "Item publicado sem declaração continua no ciclo 1, já publicado")]
    public void CicloVigenteDe_PublicadoSemDeclaracao_EhOCiclo1Publicado()
    {
        AtoDoProcesso primeira = Original(_preliminar, 1);

        CicloVigenteDoItem ciclo = Ciclos([primeira], []).CicloVigenteDe(OcorrenciaDaPublicacao.DoItem(_preliminar.Chave));

        ciclo.Should().Be(new CicloVigenteDoItem(1, primeira, null));
    }

    [Fact(DisplayName = "Declaração depois da publicação abre o ciclo 2, aberto, que substitui a publicação do ciclo 1")]
    public void CicloVigenteDe_DeclaracaoDepoisDaPublicacao_AbreOCiclo2()
    {
        AtoDoProcesso primeira = Original(_preliminar, 1);

        CicloVigenteDoItem ciclo = Ciclos([primeira], [Declaracao(_preliminar, OrdemPosterior)]).CicloVigenteDe(OcorrenciaDaPublicacao.DoItem(_preliminar.Chave));

        ciclo.Should().Be(new CicloVigenteDoItem(2, null, primeira));
    }

    [Fact(DisplayName = "Declaração anterior à publicação não abre ciclo")]
    public void CicloVigenteDe_DeclaracaoAnteriorAPublicacao_NaoAbreCiclo()
    {
        AtoDoProcesso primeira = Original(_preliminar, 1);

        CicloVigenteDoItem ciclo = Ciclos([primeira], [Declaracao(_preliminar, OrdemAnterior)]).CicloVigenteDe(OcorrenciaDaPublicacao.DoItem(_preliminar.Chave));

        ciclo.Numero.Should().Be(1);
        ciclo.Publicacao.Should().BeSameAs(primeira);
    }

    [Fact(DisplayName = "A declaração de uma versão anterior continua valendo depois de outra retificação que não declara o item")]
    public void CicloVigenteDe_RetificacaoSeguinteSemDeclararOItem_MantemOCiclo2Aberto()
    {
        IdentidadeDoItemDoEdital outro = UmItem();
        AtoDoProcesso primeira = Original(_preliminar, 1);
        CicloNovoDeclaradoNaVersao[] declaracoes = [Declaracao(_preliminar, OrdemPosterior), Declaracao(outro, OrdemPosterior + 1)];

        CiclosDosItensDoEdital ciclos = Ciclos([primeira], declaracoes);

        ciclos.CicloVigenteDe(OcorrenciaDaPublicacao.DoItem(_preliminar.Chave)).Should().Be(new CicloVigenteDoItem(2, null, primeira));
        ciclos.CicloVigenteDe(OcorrenciaDaPublicacao.DoItem(outro.Chave)).Should().Be(new CicloVigenteDoItem(1, null, null));
    }

    [Fact(DisplayName = "Duas declarações seguidas antes do novo resultado abrem um só ciclo")]
    public void CicloVigenteDe_DuasDeclaracoesSeguidas_AbremUmSoCiclo()
    {
        AtoDoProcesso primeira = Original(_preliminar, 1);

        CicloVigenteDoItem ciclo = Ciclos([primeira], [Declaracao(_preliminar, OrdemPosterior), Declaracao(_preliminar, OrdemPosterior + 1)])
            .CicloVigenteDe(OcorrenciaDaPublicacao.DoItem(_preliminar.Chave));

        ciclo.Should().Be(new CicloVigenteDoItem(2, null, primeira));
    }

    [Fact(DisplayName = "Declaração de item que nunca saiu não abre ciclo")]
    public void CicloVigenteDe_DeclaracaoSemPublicacao_NaoAbreCiclo()
    {
        CicloVigenteDoItem ciclo = Ciclos([], [Declaracao(_preliminar, OrdemPosterior)]).CicloVigenteDe(OcorrenciaDaPublicacao.DoItem(_preliminar.Chave));

        ciclo.Should().Be(new CicloVigenteDoItem(1, null, null));
    }

    [Fact(DisplayName = "Com o novo resultado publicado, o ciclo 2 está publicado e substitui o ciclo 1")]
    public void CicloVigenteDe_Ciclo2Publicado_SubstituiOCiclo1()
    {
        AtoDoProcesso primeira = Original(_preliminar, 1);
        AtoDoProcesso segunda = Original(_preliminar, 2, primeira);

        CiclosDosItensDoEdital ciclos = Ciclos([primeira, segunda], []);

        ciclos.CicloVigenteDe(OcorrenciaDaPublicacao.DoItem(_preliminar.Chave)).Should().Be(new CicloVigenteDoItem(2, segunda, primeira));
        ciclos.PublicacoesSubstituidasDe(OcorrenciaDaPublicacao.DoItem(_preliminar.Chave)).Should().Equal(primeira);
    }

    [Fact(DisplayName = "O ciclo vem do número gravado no ato, e não do instante da publicação")]
    public void CicloVigenteDe_Ciclo2PublicadoComInstanteAnterior_ContinuaSendoOCiclo2()
    {
        AtoDoProcesso primeira = Original(_preliminar, 1, instante: Agora);
        AtoDoProcesso segunda = Original(_preliminar, 2, primeira, instante: Agora.AddHours(-2));

        CicloVigenteDoItem ciclo = Ciclos([segunda, primeira], []).CicloVigenteDe(OcorrenciaDaPublicacao.DoItem(_preliminar.Chave));

        ciclo.Should().Be(new CicloVigenteDoItem(2, segunda, primeira));
    }

    [Fact(DisplayName = "Com o ciclo 2 aberto, as publicações substituídas são só a do ciclo 1")]
    public void PublicacoesSubstituidasDe_Ciclo2Aberto_ListaOCiclo1()
    {
        AtoDoProcesso primeira = Original(_preliminar, 1);

        CiclosDosItensDoEdital ciclos = Ciclos([primeira], [Declaracao(_preliminar, OrdemPosterior)]);

        ciclos.PublicacoesSubstituidasDe(OcorrenciaDaPublicacao.DoItem(_preliminar.Chave)).Should().Equal(primeira);
    }

    [Fact(DisplayName = "No ciclo 1 nada foi substituído")]
    public void PublicacoesSubstituidasDe_Ciclo1_NaoListaNada() =>
        Ciclos([Original(_preliminar, 1)], []).PublicacoesSubstituidasDe(OcorrenciaDaPublicacao.DoItem(_preliminar.Chave)).Should().BeEmpty();

    [Fact(DisplayName = "A publicação consolidada não pertence à ocorrência de uma banca")]
    public void CicloVigenteDe_BancaDiferente_ConsultaOcorrenciaDistinta()
    {
        AtoDoProcesso publicacao = Original(_preliminar, 1);
        CiclosDosItensDoEdital ciclos = Ciclos([publicacao], []);
        OcorrenciaDaPublicacao consolidada = OcorrenciaDaPublicacao.DoItem(_preliminar.Chave);
        OcorrenciaDaPublicacao deBanca = new(_preliminar.Chave, null, Guid.NewGuid());

        ciclos.CicloVigenteDe(consolidada).Publicacao.Should().BeSameAs(publicacao);
        ciclos.CicloVigenteDe(deBanca).Publicacao.Should().BeNull();
    }

    [Fact(DisplayName = "Publicações com contexto leem o ciclo e a antecessora da extensão")]
    public void CicloVigenteDe_PublicacoesComContexto_ReconheceCicloEAntecessora()
    {
        ContextoDaPublicacao contexto = new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        AtoDoProcesso primeira = OriginalComContexto(_preliminar, contexto, 1, null);
        AtoDoProcesso segunda = OriginalComContexto(_preliminar, contexto, 2, primeira.Id);
        OcorrenciaDaPublicacao ocorrencia = new(_preliminar.Chave, contexto.ChamadaId, contexto.BancaId);

        CiclosDosItensDoEdital ciclos = Ciclos([segunda, primeira], []);

        ciclos.CicloVigenteDe(ocorrencia).Should().Be(new CicloVigenteDoItem(2, segunda, primeira));
        ciclos.PublicacoesSubstituidasDe(ocorrencia).Should().Equal(primeira);
    }

    [Fact(DisplayName = "A unicidade da ocorrência é traduzida para produto já publicado")]
    public void Traduzir_IdentidadeComContextoDuplicada_RetornaProdutoJaPublicado()
    {
        ContextoDaPublicacao contexto = new(Guid.NewGuid(), Guid.NewGuid());
        AtoDoProcesso ato = OriginalComContexto(_preliminar, contexto, 1, null);

        ConflitoNaGravacaoDoAtoDoProcesso.Traduzir("ux_publicacoes_com_contexto_ocorrencia", ato)!.Code
            .Should().Be(AtoDoProcessoErrorCodes.ProdutoJaPublicado);
        ConflitoNaGravacaoDoAtoDoProcesso.Traduzir("outra_restricao", ato).Should().BeNull();
    }

    [Fact]
    public async Task PreliminarFechado_ComposicaoNaMesmaChamada_FechaSomenteOComposto()
    {
        (ConfiguracaoPublicada configuracao, ProdutoDaFase produto, _) = await ConfiguracaoComPar();
        Guid processo = Guid.NewGuid();
        ContextoDaPublicacao contexto = new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        ContextoDaPublicacao outraBanca = new(contexto.ChamadaId, contexto.VersaoDaConfiguracaoId, Guid.NewGuid());
        AtoDoProcesso primeiro = AtoComComposicao(_preliminar, processo, contexto, []);
        AtoDoProcesso segundo = AtoComComposicao(_preliminar, processo, outraBanca, []);
        IdentidadeDoItemDoEdital definitivo = IdentidadeDoItemDoEdital.DaChaveGravada(_preliminar.Chave.Replace("PRELIMINAR", "DEFINITIVO", StringComparison.Ordinal));
        AtoDoProcesso composto = AtoComComposicao(definitivo, processo, contexto, [primeiro.Id]);
        CiclosDosItensDoEdital ciclos = Ciclos([primeiro, segundo, composto], []);

        ciclos.PreliminarFechado(primeiro, produto.Id, configuracao).Should().BeTrue();
        ciclos.PreliminarFechado(segundo, produto.Id, configuracao).Should().BeFalse();
    }

    [Fact]
    public async Task PreliminarFechado_DefinitivoDeOutraChamada_NaoFecha()
    {
        (ConfiguracaoPublicada configuracao, ProdutoDaFase produto, IdentidadeDoItemDoEdital item) = await ConfiguracaoComPar();
        Guid processo = Guid.NewGuid();
        ContextoDaPublicacao chamada = new(Guid.NewGuid(), Guid.NewGuid());
        AtoDoProcesso preliminar = AtoComComposicao(_preliminar, processo, chamada, []);
        AtoDoProcesso definitivo = AtoComComposicao(item, processo, new(Guid.NewGuid(), chamada.VersaoDaConfiguracaoId), [preliminar.Id]);
        CiclosDosItensDoEdital ciclos = Ciclos([preliminar, definitivo, Original(item, 1)], []);

        ciclos.PreliminarFechado(preliminar, produto.Id, configuracao).Should().BeFalse();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PreliminarFechado_SemContexto_ConsideraDefinitivoPublicado(bool publicado)
    {
        (ConfiguracaoPublicada configuracao, ProdutoDaFase produto, IdentidadeDoItemDoEdital item) = await ConfiguracaoComPar();
        AtoDoProcesso preliminar = Original(_preliminar, 1);
        AtoDoProcesso[] atos = publicado ? [preliminar, Original(item, 1)] : [preliminar];

        Ciclos(atos, []).PreliminarFechado(preliminar, produto.Id, configuracao).Should().Be(publicado);
    }

    private static async Task<(ConfiguracaoPublicada Configuracao, ProdutoDaFase Preliminar, IdentidadeDoItemDoEdital Definitivo)> ConfiguracaoComPar()
    {
        CenarioDosProdutosPrevistos cenario = new();
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = CenarioDosProdutosPrevistos.Par();
        cenario.Cronograma([CenarioDosProdutosPrevistos.Fase("HOMOLOGACAO_INSCRICOES", 1, preliminar, definitivo)]);
        ConfiguracaoPublicada configuracao = (await cenario.VigenteAsync()).Configuracao;
        return (configuracao, preliminar, cenario.ItensDoCronograma[definitivo.Id]);
    }

    private static AtoDoProcesso AtoComComposicao(IdentidadeDoItemDoEdital item, Guid processo, ContextoDaPublicacao contexto, Guid[] preliminares) =>
        AtoDoProcesso.Registrar(new NovoAtoDoProcesso(Guid.NewGuid(), processo, CenarioDaPublicacaoDoProdutoDoEdital.Materia,
            "Resultado", "1/2027", new DateOnly(2027, 1, 20), "Responsável", "uni", "processo", Guid.NewGuid(), [],
            PublicacaoDoItem: PublicacaoDoItemDoEdital.Original(item, 1, contexto: contexto), PreliminaresDoDefinitivo: preliminares), Agora).Value!;

    private static AtoDoProcesso OriginalComContexto(IdentidadeDoItemDoEdital item, ContextoDaPublicacao contexto, int ciclo, Guid? anterior) =>
        AtoDoProcesso.Registrar(
            new NovoAtoDoProcesso(
                Guid.CreateVersion7(), Guid.CreateVersion7(), CenarioDaPublicacaoDoProdutoDoEdital.Materia, "Resultado da homologação",
                "1/2027", new DateOnly(2027, 1, 20), "Diretor do CEPS", "ceps", "psm-medicina-2027", Guid.CreateVersion7(), [],
                PublicacaoDoItem: PublicacaoDoItemDoEdital.Original(item, ciclo, anterior, contexto)),
            Agora).Value!;

    private static CiclosDosItensDoEdital Ciclos(IEnumerable<AtoDoProcesso> atos, IEnumerable<CicloNovoDeclaradoNaVersao> declaracoes) =>
        new(CadeiasDosProdutosPrevistos.De(atos), declaracoes);

    private static CicloNovoDeclaradoNaVersao Declaracao(IdentidadeDoItemDoEdital item, long ordemDeRegistro) => new(item, ordemDeRegistro);

    private static IdentidadeDoItemDoEdital UmItem()
    {
        ProdutoDaFase preliminar = ProdutoDaFase.Criar(CenarioDaPublicacaoDoProdutoDoEdital.Materia, PapelDaPublicacaoPrevista.Preliminar);

        return IdentidadeDoItemDoEdital.DaFase(CenarioDaPublicacaoDoProdutoDoEdital.Fase("HOMOLOGACAO_INSCRICOES", 1, preliminar), preliminar);
    }

    private static AtoDoProcesso Original(
        IdentidadeDoItemDoEdital item, int ciclo, AtoDoProcesso? substitui = null, DateTimeOffset? instante = null) =>
        AtoDoProcesso.Registrar(
            new NovoAtoDoProcesso(
                Guid.CreateVersion7(), Guid.CreateVersion7(), CenarioDaPublicacaoDoProdutoDoEdital.Materia, "Resultado da homologação",
                "1/2027", new DateOnly(2027, 1, 20), "Diretor do CEPS", "ceps", "psm-medicina-2027", Guid.CreateVersion7(), [],
                PublicacaoDoItem: PublicacaoDoItemDoEdital.Original(item, ciclo, substitui?.Id)),
            instante ?? Agora).Value!;
}
