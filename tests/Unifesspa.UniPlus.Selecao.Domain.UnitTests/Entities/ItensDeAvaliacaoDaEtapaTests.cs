namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Xunit;

/// <summary>
/// Os itens de avaliação e a escala de atendimento da etapa: o que a gravação recusa, em rascunho
/// também, e a identidade estável do item.
/// </summary>
public sealed class ItensDeAvaliacaoDaEtapaTests
{
    private static TipoEtapaSnapshot Tipo(bool doEnem = false) =>
        TipoEtapaSnapshot.Criar(Guid.CreateVersion7(), "ENTREVISTA", "Entrevista", admitePontuacao: true, admiteEliminacao: true, notaDeOrigemNoEnem: doEnem, exigeCorrecaoIndependente: false).Value!;

    private static readonly NivelDeAtendimentoDeclarado[] EscalaCompleta =
    [
        new("Atendeu", 1m, null),
        new("Atendeu parcialmente", 0.5m, null),
        new("Não atendeu", 0m, null),
    ];

    private static Result<EtapaProcesso> Criar(
        IReadOnlyList<ItemDeAvaliacaoDeclarado>? itens,
        IReadOnlyList<NivelDeAtendimentoDeclarado?>? escala = null,
        FormaDeAvaliacao? forma = FormaDeAvaliacao.Humana,
        decimal? passo = null,
        bool doEnem = false) =>
        EtapaProcesso.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("etapa").Value!,
            new IdentificacaoDaEtapa(Nome: "Entrevista", Carater: CaraterEtapa.Classificatoria, TipoEtapa: Tipo(doEnem), Ordem: 1, FaseCodigo: null),
            new DeclaracaoDaAvaliacaoDaEtapa(Peso: 1m, NotaMinima: null, NotaMaxima: 10m, PassoDoLancamento: passo, FormaDeAvaliacao: forma, RegraConsolidacao: null, EscalaDeAtendimento: escala),
            itens);

    private static ItemDeAvaliacaoDeclarado Item(string rotulo, decimal pontuacao, Guid? id = null) => new(id, rotulo, pontuacao);

    private static string[] Codigos(Result<EtapaProcesso> resultado) =>
        [.. resultado.Errors.Select(static e => e.Error.Code)];

    [Fact(DisplayName = "Os itens e a escala válidos são gravados, e a escala mantém a ordem declarada")]
    public void Criar_ItensEEscalaValidos_Grava()
    {
        EtapaProcesso etapa = Criar([Item("Clareza", 4m), Item("Domínio do tema", 6m)], EscalaCompleta.Reverse().ToArray()).Value!;

        etapa.ItensDeAvaliacao.Select(static i => (i.Rotulo, i.Ordem)).Should().Equal(("Clareza", 1), ("Domínio do tema", 2));
        etapa.EscalaDeAtendimento!.Select(static n => (n.Fracao, n.Ordem)).Should().Equal((0m, 1), (0.5m, 2), (1m, 3));
    }

    [Fact(DisplayName = "A ordem dos níveis é a posição em que foram declarados")]
    public void Criar_Niveis_UsaPosicao()
    {
        NivelDeAtendimentoDeclarado[] niveis = [new("Parcial", 0.5m, null), new("Completo", 1m, null)];
        EtapaProcesso etapa = Criar([Item("Critério", 10m)], niveis).Value!;

        etapa.EscalaDeAtendimento!.Select(static nivel => (nivel.Rotulo, nivel.Ordem))
            .Should().Equal(("Parcial", 1), ("Completo", 2));
    }

    [Fact(DisplayName = "A lista vazia não produz itens nem escala")]
    public void Criar_ListasVazias_NaoProduzItensOuEscala()
    {
        EtapaProcesso etapa = Criar([], []).Value!;

        etapa.ItensDeAvaliacao.Should().BeEmpty();
        etapa.EscalaDeAtendimento.Should().BeNull();
    }

    [Fact(DisplayName = "Reordenar itens não altera a entrada do resultado preliminar")]
    public void AtualizarDados_ItensReordenados_NaoAlteraEntradaDoPreliminar()
    {
        EtapaProcesso etapa = Criar([Item("A", 4m), Item("B", 6m)]).Value!;
        EntradaDoPreliminar anterior = etapa.EntradaDoPreliminar();
        ItemDeAvaliacao[] itens = [.. etapa.ItensDeAvaliacao];
        etapa.AtualizarDados(
            new IdentificacaoDaEtapa(etapa.Nome, etapa.Carater, etapa.TipoEtapa, etapa.Ordem, etapa.FaseCodigo),
            new DeclaracaoDaAvaliacaoDaEtapa(etapa.Peso, etapa.NotaMinima, etapa.NotaMaxima, etapa.PassoDoLancamento, etapa.FormaDeAvaliacao, etapa.RegraConsolidacao, null),
            [Item("B", 6m, itens[1].Id), Item("A", 4m, itens[0].Id)]).IsSuccess.Should().BeTrue();

        etapa.ItensDeAvaliacao.Select(static item => (item.Rotulo, item.Ordem)).Should().Equal(("B", 1), ("A", 2));
        etapa.EntradaDoPreliminar().Should().Be(anterior);
    }

    [Fact(DisplayName = "O rótulo do item é obrigatório")]
    public void Criar_ItemSemRotulo_Recusa()
    {
        Result<EtapaProcesso> resultado = Criar([Item("  ", 10m)]);

        resultado.Errors.Should().ContainSingle().Which.Field.Should().Be("itensDeAvaliacao[0].rotulo");
        Codigos(resultado).Should().Equal(ItemDeAvaliacao.RotuloInvalido);
    }

    [Fact(DisplayName = "Dois itens com o mesmo rótulo, mesmo em forma Unicode diferente, são recusados")]
    public void Criar_RotuloDuplicadoEmFormaUnicodeDiferente_Recusa()
    {
        Result<EtapaProcesso> resultado = Criar([Item("Redação", 5m), Item("Redac\u0327a\u0303o", 5m)]);

        resultado.Errors.Should().ContainSingle().Which.Field.Should().Be("itensDeAvaliacao[1].rotulo");
        Codigos(resultado).Should().Equal(ItemDeAvaliacao.RotuloDuplicado);
    }

    [Fact(DisplayName = "O mesmo id de item informado duas vezes na etapa é recusado")]
    public void Criar_IdDeItemRepetido_Recusa()
    {
        Guid id = Guid.CreateVersion7();

        Codigos(Criar([Item("A", 5m, id), Item("B", 5m, id)])).Should().Equal(ItemDeAvaliacao.IdDuplicado);
    }

    [Theory(DisplayName = "A pontuação do item deve ser maior que zero")]
    [InlineData(0)]
    [InlineData(-1)]
    public void Criar_PontuacaoNaoPositiva_Recusa(int pontuacao) =>
        Codigos(Criar([Item("A", pontuacao)])).Should().Equal(ItemDeAvaliacao.PontuacaoMaximaInvalida);

    [Fact(DisplayName = "Com passo, a pontuação do item deve ser múltipla dele; sem passo, qualquer valor positivo serve")]
    public void Criar_PontuacaoForaDoPasso_Recusa()
    {
        Codigos(Criar([Item("A", 2.3m), Item("B", 7.5m)], passo: 0.5m)).Should().Equal(ItemDeAvaliacao.PontuacaoForaDoPasso);
        Criar([Item("A", 2.3m), Item("B", 7.7m)]).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "Os erros de vários itens acumulam em uma só recusa")]
    public void Criar_VariosItensInvalidos_AcumulaOsErros()
    {
        Result<EtapaProcesso> resultado = Criar([Item("", 0m), Item("B", 5m), Item("B", 5m)]);

        resultado.Errors.Select(static e => e.Field).Should().BeEquivalentTo(
            "itensDeAvaliacao[0].rotulo", "itensDeAvaliacao[0].pontuacaoMaxima", "itensDeAvaliacao[2].rotulo");
    }

    [Fact(DisplayName = "A soma das pontuações diferente da nota máxima não recusa a gravação: é pendência da publicação")]
    public void Criar_SomaDiferenteDaNotaMaxima_Grava() =>
        Criar([Item("A", 3m), Item("B", 3m)]).IsSuccess.Should().BeTrue();

    [Fact(DisplayName = "A escala exige um nível que valha a pontuação inteira")]
    public void Criar_EscalaSemNivelCompleto_Recusa() =>
        Codigos(Criar([Item("A", 10m)], [new("Atendeu parcialmente", 0.5m, null), new("Não atendeu", 0m, null)]))
            .Should().Equal(NiveisDeAtendimento.SemNivelCompleto);

    [Theory(DisplayName = "A fração do nível fica entre 0 e 1")]
    [InlineData(-0.1)]
    [InlineData(1.1)]
    public void Criar_FracaoForaDoIntervalo_Recusa(double fracao)
    {
        Result<EtapaProcesso> resultado = Criar([Item("A", 10m)], [new("Atendeu", 1m, null), new("Excedeu", (decimal)fracao, null)]);

        resultado.Errors.Should().ContainSingle().Which.Field.Should().Be("escalaDeAtendimento[1].fracao");
        Codigos(resultado).Should().Equal(NiveisDeAtendimento.FracaoInvalida);
    }

    [Fact(DisplayName = "O rótulo do nível é obrigatório e não se repete na escala")]
    public void Criar_NiveisComRotuloInvalido_Recusa() =>
        Codigos(Criar([Item("A", 10m)], [new("Atendeu", 1m, null), new(" ", 0.5m, null), new("Atendeu", 0m, null)]))
            .Should().BeEquivalentTo(NiveisDeAtendimento.RotuloInvalido, NiveisDeAtendimento.NivelDuplicado);

    [Fact(DisplayName = "A escala só vale com itens")]
    public void Criar_EscalaSemItens_Recusa() =>
        Codigos(Criar([], EscalaCompleta)).Should().Equal(EtapaProcessoErrorCodes.EscalaSemItens);

    [Fact(DisplayName = "A escala nunca vale na forma objetiva")]
    public void Criar_EscalaNaFormaObjetiva_Recusa() =>
        Codigos(Criar([Item("A", 10m)], EscalaCompleta, FormaDeAvaliacao.Objetiva)).Should().Equal(EtapaProcessoErrorCodes.EscalaNaFormaObjetiva);

    [Fact(DisplayName = "Em rascunho, a escala sem forma declarada é gravada: a falta da forma é do gate")]
    public void Criar_EscalaSemForma_Grava() =>
        Criar([Item("A", 10m)], EscalaCompleta, forma: null).IsSuccess.Should().BeTrue();

    [Fact(DisplayName = "Com escala, o passo do lançamento é recusado")]
    public void Criar_PassoComEscala_Recusa()
    {
        Result<EtapaProcesso> resultado = Criar([Item("A", 10m)], EscalaCompleta, passo: 0.5m);

        resultado.Errors.Should().ContainSingle().Which.Field.Should().Be("passoDoLancamento");
        Codigos(resultado).Should().Equal(EtapaProcessoErrorCodes.PassoComEscalaDeAtendimento);
    }

    [Fact(DisplayName = "A etapa de nota do ENEM recusa itens e escala, cada um no seu campo")]
    public void Criar_ItensEEscalaNaEtapaDoEnem_Recusa()
    {
        Result<EtapaProcesso> resultado = Criar([Item("A", 10m)], EscalaCompleta, forma: null, doEnem: true);

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().BeEquivalentTo(
        [
            ("itensDeAvaliacao", EtapaProcessoErrorCodes.ItensNaEtapaDoEnem),
            ("escalaDeAtendimento", EtapaProcessoErrorCodes.ItensNaEtapaDoEnem),
        ]);
    }

    [Fact(DisplayName = "O item com o id de um existente é a mesma linha: o rótulo muda e o id continua")]
    public void AtualizarDados_ItemComIdExistente_PreservaOId()
    {
        EtapaProcesso etapa = Criar([Item("Clareza", 4m), Item("Domínio", 6m)]).Value!;
        Guid idDaClareza = etapa.ItensDeAvaliacao.Single(static i => i.Rotulo == "Clareza").Id;

        etapa.AtualizarDados(
            new IdentificacaoDaEtapa(Nome: "Entrevista", Carater: CaraterEtapa.Classificatoria, TipoEtapa: Tipo(), Ordem: 1, FaseCodigo: null),
            new DeclaracaoDaAvaliacaoDaEtapa(Peso: 1m, NotaMinima: null, NotaMaxima: 10m, PassoDoLancamento: null, FormaDeAvaliacao: FormaDeAvaliacao.Humana, RegraConsolidacao: null, EscalaDeAtendimento: null),
            [Item("Objetividade", 5m, idDaClareza), Item("Domínio", 5m)]).IsSuccess.Should().BeTrue();

        etapa.ItensDeAvaliacao.Should().Contain(i => i.Id == idDaClareza && i.Rotulo == "Objetividade" && i.PontuacaoMaxima == 5m);
        etapa.ItensDeAvaliacao.Should().HaveCount(2);
    }

    [Fact(DisplayName = "O item sem id, ou com um que a etapa não conhece, é um item novo e o que saiu da lista é removido")]
    public void AtualizarDados_ItemSemIdOuComIdDesconhecido_CriaItemNovo()
    {
        EtapaProcesso etapa = Criar([Item("Clareza", 4m), Item("Domínio", 6m)]).Value!;
        HashSet<Guid> antes = [.. etapa.ItensDeAvaliacao.Select(static i => i.Id)];
        Guid desconhecido = Guid.CreateVersion7();

        etapa.AtualizarDados(
            new IdentificacaoDaEtapa(Nome: "Entrevista", Carater: CaraterEtapa.Classificatoria, TipoEtapa: Tipo(), Ordem: 1, FaseCodigo: null),
            new DeclaracaoDaAvaliacaoDaEtapa(Peso: 1m, NotaMinima: null, NotaMaxima: 10m, PassoDoLancamento: null, FormaDeAvaliacao: FormaDeAvaliacao.Humana, RegraConsolidacao: null, EscalaDeAtendimento: null),
            [Item("Postura", 5m), Item("Fluência", 5m, desconhecido)]).IsSuccess.Should().BeTrue();

        etapa.ItensDeAvaliacao.Select(static i => i.Id).Should().NotIntersectWith(antes).And.NotContain(desconhecido);
        etapa.ItensDeAvaliacao.Should().HaveCount(2);
    }

    [Fact(DisplayName = "A recusa na atualização deixa os itens como estavam")]
    public void AtualizarDados_Recusada_NaoAlteraOsItens()
    {
        EtapaProcesso etapa = Criar([Item("Clareza", 10m)]).Value!;

        etapa.AtualizarDados(
            new IdentificacaoDaEtapa(Nome: "Entrevista", Carater: CaraterEtapa.Classificatoria, TipoEtapa: Tipo(), Ordem: 1, FaseCodigo: null),
            new DeclaracaoDaAvaliacaoDaEtapa(Peso: 1m, NotaMinima: null, NotaMaxima: 10m, PassoDoLancamento: null, FormaDeAvaliacao: FormaDeAvaliacao.Humana, RegraConsolidacao: null, EscalaDeAtendimento: null),
            [Item("", 10m)]).IsFailure.Should().BeTrue();

        etapa.ItensDeAvaliacao.Should().ContainSingle().Which.Rotulo.Should().Be("Clareza");
    }
}
