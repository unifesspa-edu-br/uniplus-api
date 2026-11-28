namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao.FaseDaRetificacaoDeTeste;

/// <summary>
/// A conferência do ciclo novo contra o que o pedido declara: as declarações se resolvem contra a versão publicada,
/// a recusa do declarado aponta o item do pedido e a do não declarado cita o tipo de ato e o lugar, sempre pelo nome.
/// </summary>
public sealed class ConferenciaDosCiclosNovosDeclaradosTests
{
    private const string Prova = "RESULTADO_PROVA";
    private const string Analise = "RESULTADO_ANALISE";
    private static readonly DateTimeOffset UmDiaDepois = Instante.AddDays(1);

    [Fact(DisplayName = "Sem piso e sem declaração a lista de recusas é vazia")]
    public void SemPisoESemDeclaracao_NaoRecusa()
    {
        Publicado publicado = new();

        publicado.Conferir(publicado.Fases, CiclosNovosDeclarados.Nenhum).Should().BeEmpty();
    }

    [Fact(DisplayName = "Declarar o preliminar publicado e aberto de uma etapa, acima do piso, é aceito")]
    public void DeclararEtapaAcimaDoPiso_EAceito()
    {
        Publicado publicado = new();

        publicado.Conferir(publicado.Fases, Declarados(publicado.CicloDaEtapa(0))).Should().BeEmpty();
    }

    [Fact(DisplayName = "Declarar os preliminares de uma fase pela chave cobre o piso e não recusa")]
    public void DeclararOPisoDaFase_NaoRecusa()
    {
        Publicado publicado = new();

        publicado.Conferir(publicado.ComPrazoNovoEm(publicado.ProvaDaFase), Declarados(publicado.CicloDaFase(0, Prova), publicado.CicloDaFase(1, Analise)), publicado.PublicadosDaFase).Should().BeEmpty();
    }

    [Fact(DisplayName = "Declarar fase que a versão publicada não tem é recusado no item do pedido, com o nome do tipo de ato")]
    public void FaseInexistente_ERecusadaNoItem()
    {
        Publicado publicado = new();
        CicloNovoDeclarado deFaseAusente = CicloNovoDeclarado.Criar(1, "outra", null, Prova, PapelDaPublicacaoPrevista.Preliminar).Value!;

        FieldError recusa = publicado.Conferir(publicado.Fases, Declarados(deFaseAusente)).Should().ContainSingle().Subject;

        recusa.Field.Should().Be("ciclosNovos[1]");
        recusa.Error.Code.Should().Be(RetificacaoErrorCodes.CicloNovoDeItemSemPreliminarAberto);
        recusa.Error.Message.Should().Contain("'Resultado da prova'").And.NotContain(Prova);
    }

    [Fact(DisplayName = "Declarar tipo de ato que o lugar não tem é recusado no item do pedido, sem citar o código")]
    public void ProdutoInexistente_ERecusadoNoItem()
    {
        Publicado publicado = new();
        CicloNovoDeclarado semProduto = CicloNovoDeclarado.Criar(0, "prova", null, "RESULTADO_INEXISTENTE", PapelDaPublicacaoPrevista.Preliminar).Value!;

        FieldError recusa = publicado.Conferir(publicado.Fases, Declarados(semProduto)).Should().ContainSingle().Subject;

        recusa.Field.Should().Be("ciclosNovos[0]");
        recusa.Error.Code.Should().Be(RetificacaoErrorCodes.CicloNovoDeItemSemPreliminarAberto);
        recusa.Error.Message.Should().NotContain("RESULTADO_INEXISTENTE");
    }

    [Fact(DisplayName = "Declarar o definitivo é recusado no item do pedido, ainda que ele exista e o ciclo esteja aberto")]
    public void Definitivo_ERecusadoNoItem()
    {
        Publicado publicado = new();

        FieldError recusa = publicado.Conferir(publicado.Fases, Declarados(publicado.CicloDaFase(0, Prova, PapelDaPublicacaoPrevista.Definitivo))).Should().ContainSingle().Subject;

        recusa.Field.Should().Be("ciclosNovos[0]");
        recusa.Error.Code.Should().Be(RetificacaoErrorCodes.CicloNovoDeItemSemPreliminarAberto);
        recusa.Error.Message.Should().Contain("'Resultado da prova'").And.Contain("definitivo");
    }

    [Fact(DisplayName = "Declarar o preliminar que não foi publicado é recusado no item do pedido")]
    public void PreliminarNaoPublicado_ERecusadoNoItem()
    {
        Publicado publicado = new();

        FieldError recusa = publicado.Conferir(publicado.Fases, Declarados(publicado.CicloDaFase(2, Analise)), publicados: []).Should().ContainSingle().Subject;

        recusa.Field.Should().Be("ciclosNovos[2]");
        recusa.Error.Message.Should().Contain("'Resultado da análise'");
    }

    [Fact(DisplayName = "O preliminar de fase não declarado é recusado sem campo, com o nome do tipo de ato e a fase")]
    public void FaseNaoDeclarada_ERecusadaSemCampo()
    {
        Publicado publicado = new();
        CiclosNovosDeclarados soAAnalise = Declarados(publicado.CicloDaFase(0, Analise));

        FieldError recusa = publicado.Conferir(publicado.ComPrazoNovoEm(publicado.ProvaDaFase), soAAnalise, publicado.PublicadosDaFase).Should().ContainSingle().Subject;

        recusa.Field.Should().BeNull();
        recusa.Error.Code.Should().Be(RetificacaoErrorCodes.CicloNovoNaoDeclarado);
        recusa.Error.Message.Should().Contain("do resultado preliminar 'Resultado da prova'").And.Contain($"na fase {publicado.ProvaDaFase.Citacao}");
    }

    [Fact(DisplayName = "O preliminar de etapa não declarado é recusado com o nome e a ordem da etapa")]
    public void EtapaNaoDeclarada_CitaNomeEOrdemDaEtapa()
    {
        Publicado publicado = new();

        FieldError recusa = publicado.Conferir(publicado.Fases, CiclosNovosDeclarados.Nenhum, [publicado.ItemDaEtapa(), publicado.ItemDaFase(Prova)], etapaNova: publicado.EtapaComPesoNovo(2m))
            .Should().ContainSingle().Subject;

        recusa.Field.Should().BeNull();
        recusa.Error.Message.Should().Contain("na etapa 'Prova objetiva' (ordem 1)");
    }

    [Fact(DisplayName = "O mesmo tipo de ato em duas etapas é distinguível pelo nome da etapa na mensagem")]
    public void MesmoAtoEmDuasEtapas_DistingueOLugar()
    {
        IReadOnlyList<FieldError> recusas = ConferirDuasEtapasComOMesmoAto();

        recusas.Should().HaveCount(2);
        recusas.Select(static r => r.Error.Message).Should().OnlyHaveUniqueItems();
        recusas.Count(static r => r.Error.Message.Contains("'Prova A'", StringComparison.Ordinal)).Should().Be(1);
        recusas.Count(static r => r.Error.Message.Contains("'Prova B'", StringComparison.Ordinal)).Should().Be(1);
    }

    [Fact(DisplayName = "As recusas saem em dois grupos: o não declarado primeiro, pelo código do tipo de ato, e depois o declarado, pela posição no pedido")]
    public void Recusas_SaemNaOrdemDosGrupos()
    {
        Publicado publicado = new();
        CiclosNovosDeclarados declarados = Declarados(
            publicado.CicloDaFase(3, Analise, PapelDaPublicacaoPrevista.Definitivo), publicado.CicloDaFase(1, Prova, PapelDaPublicacaoPrevista.Definitivo));

        IReadOnlyList<FieldError> recusas = publicado.Conferir(publicado.ComPrazoNovoEm(publicado.ProvaDaFase), declarados, publicado.PublicadosDaFase);

        recusas.Select(static r => r.Error.Code).Should().Equal(
            RetificacaoErrorCodes.CicloNovoNaoDeclarado, RetificacaoErrorCodes.CicloNovoNaoDeclarado,
            RetificacaoErrorCodes.CicloNovoDeItemSemPreliminarAberto, RetificacaoErrorCodes.CicloNovoDeItemSemPreliminarAberto);
        recusas.Select(static r => r.Field).Should().Equal(null, null, "ciclosNovos[1]", "ciclosNovos[3]");
        recusas[0].Error.Message.Should().Contain("'Resultado da análise'");
        recusas[1].Error.Message.Should().Contain("'Resultado da prova'");
        recusas[2].Error.Message.Should().Contain("'Resultado da prova'");
        recusas[3].Error.Message.Should().Contain("'Resultado da análise'");
    }

    [Fact(DisplayName = "As mensagens citam só nomes do cadastro: nunca o código do tipo de ato, a chave do lugar, a unidade nem identificador")]
    public void Mensagens_NaoTemCodigoChaveNemDadoDaUnidade()
    {
        Publicado publicado = new();
        CiclosNovosDeclarados declarados = Declarados(publicado.CicloDaFase(0, Prova, PapelDaPublicacaoPrevista.Definitivo));

        IEnumerable<string> mensagens = publicado.Conferir(publicado.ComPrazoNovoEm(publicado.ProvaDaFase), declarados, publicado.PublicadosDaFase).Select(static r => r.Error.Message);

        mensagens.Should().OnlyContain(static m => !m.Contains("RESULTADO_", StringComparison.Ordinal)
            && !m.Contains("CEPS", StringComparison.Ordinal) && !m.Contains(UnidadesDeTeste.Ceps.OrigemId.ToString(), StringComparison.Ordinal)
            && !m.Contains("fase:", StringComparison.Ordinal) && !m.Contains("etapa:", StringComparison.Ordinal));
    }

    private static IReadOnlyList<FieldError> ConferirDuasEtapasComOMesmoAto()
    {
        Guid idDaPrimeira = Guid.CreateVersion7();
        Guid idDaSegunda = Guid.CreateVersion7();
        EtapaProcesso primeira = EtapaDaProva(idDaPrimeira, "Prova A", 1m);
        EtapaProcesso segunda = EtapaDaProva(idDaSegunda, "Prova B", 1m);
        EtapaProcesso[] novas = [EtapaDaProva(idDaPrimeira, "Prova A", 2m), EtapaDaProva(idDaSegunda, "Prova B", 2m)];
        FaseCronograma fase = Fase(1, "PROVA");
        FatosDaExecucao fatos = Fatos(Iniciadas(), IdentidadeDoItemDoEdital.DaEtapa(primeira, primeira.Produtos.Single()), IdentidadeDoItemDoEdital.DaEtapa(segunda, segunda.Produtos.Single()));

        return ConferenciaDoCicloNovoDaRetificacao.Conferir([fase], [primeira, segunda], [fase], novas, CiclosNovosDeclarados.Nenhum, fatos, NomesDaVersaoPublicada);
    }

    private static EtapaProcesso EtapaDaProva(Guid id, string nome, decimal peso) =>
        EtapaComPeso(id, nome, peso, "PROVA", ProdutoDaEtapa.Criar(Prova, PapelDaPublicacaoPrevista.Preliminar));

    /// <summary>A versão publicada: inscrição e prova (com os dois resultados) e a etapa "Prova objetiva" com o preliminar da prova.</summary>
    private sealed class Publicado
    {
        private readonly ProdutoDaFase _provaPreliminar = Preliminar(Prova);
        private readonly EtapaProcesso _etapa = EtapaComPeso(Guid.Parse("0197d6f0-0000-7000-8000-00000000e7b1"), "Prova objetiva", 1m, "PROVA", ProdutoDaEtapa.Criar(Prova, PapelDaPublicacaoPrevista.Preliminar));

        internal Publicado()
        {
            Inscricao = Fase(1, "INSCRICAO");
            ProvaDaFase = Fase(2, "PROVA", produtos: [_provaPreliminar, Definitivo(Prova), Preliminar(Analise), Definitivo(Analise)]);
        }

        internal FaseCronograma Inscricao { get; }

        internal FaseCronograma ProvaDaFase { get; }

        /// <summary>Os preliminares publicados que a fase da prova declara, sem o da etapa.</summary>
        internal IdentidadeDoItemDoEdital[] PublicadosDaFase => [ItemDaFase(Prova), ItemDaFase(Analise)];

        internal FaseCronograma[] Fases => [Inscricao, ProvaDaFase];

        internal FaseCronograma[] ComPrazoNovoEm(FaseCronograma fase) =>
            [.. Fases.Select(f => f == fase ? ComJanela(f, UmDiaDepois, UmDiaDepois.AddDays(8)) : f)];

        internal EtapaProcesso EtapaComPesoNovo(decimal peso) =>
            FaseDaRetificacaoDeTeste.EtapaComPeso(_etapa.Id, "Prova objetiva", peso, "PROVA", ProdutoDaEtapa.Criar(Prova, PapelDaPublicacaoPrevista.Preliminar));

        internal IdentidadeDoItemDoEdital ItemDaFase(string ato, PapelDaPublicacaoPrevista papel = PapelDaPublicacaoPrevista.Preliminar) =>
            Item(ProvaDaFase, ProvaDaFase.Produtos.Single(p => p.AtoCodigo == ato && p.Papel == papel));

        internal IdentidadeDoItemDoEdital ItemDaEtapa() => IdentidadeDoItemDoEdital.DaEtapa(_etapa, _etapa.Produtos.Single());

        internal CicloNovoDeclarado CicloDaFase(int posicao, string ato, PapelDaPublicacaoPrevista papel = PapelDaPublicacaoPrevista.Preliminar) =>
            CicloNovoDeclarado.Criar(posicao, ProvaDaFase.Chave.Valor, null, ato, papel).Value!;

        internal CicloNovoDeclarado CicloDaEtapa(int posicao) =>
            CicloNovoDeclarado.Criar(posicao, null, _etapa.Chave.Valor, Prova, PapelDaPublicacaoPrevista.Preliminar).Value!;

        /// <summary>Confere com todos os preliminares publicados, salvo se os publicados forem dados.</summary>
        internal IReadOnlyList<FieldError> Conferir(
            FaseCronograma[] novas, CiclosNovosDeclarados declarados, IdentidadeDoItemDoEdital[]? publicados = null, EtapaProcesso? etapaNova = null) =>
            ConferenciaDoCicloNovoDaRetificacao.Conferir(
                Fases, [_etapa], novas, [etapaNova ?? _etapa], declarados,
                Fatos(Iniciadas(), publicados ?? [ItemDaEtapa(), ItemDaFase(Prova), ItemDaFase(Analise)]), NomesDaVersaoPublicada);
    }
}
