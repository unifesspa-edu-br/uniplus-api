namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A confirmação conta quem está na banca ao mesmo tempo, do instante da conferência em diante (UNI-REQ-0276 e UNI-REQ-0477).
/// As datas são dias a partir de 1º de janeiro; a conferência acontece no dia 5.
/// </summary>
public sealed class ConfirmacaoPorPeriodoTests
{
    private const int Hoje = 5;
    private static readonly DateTimeOffset Inicio = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private readonly Guid _banca = Guid.NewGuid();
    private int _pessoas;

    private DesignacaoNaBanca Titular(int de = 0, int? ate = null, FuncaoNaBanca funcao = FuncaoNaBanca.Integrante,
        bool registrada = false, string? conta = null) =>
        Linha(TitularidadeNaBanca.Titular, funcao, (de, ate), registrada, conta);

    private DesignacaoNaBanca Presidencia(int de = 0, int? ate = null) => Titular(de, ate, FuncaoNaBanca.Presidencia);

    private DesignacaoNaBanca Vice(int de = 0, int? ate = null) => Titular(de, ate, FuncaoNaBanca.VicePresidencia);

    private DesignacaoNaBanca Suplente(int de = 0, int? ate = null) =>
        Linha(TitularidadeNaBanca.Suplente, FuncaoNaBanca.Integrante, (de, ate), registrada: false, conta: null);

    private DesignacaoNaBanca Linha(TitularidadeNaBanca titularidade, FuncaoNaBanca funcao, (int De, int? Ate) dias, bool registrada,
        string? conta)
    {
        DesignacaoNaBanca linha = DesignacaoNaBanca.Criar(_banca, new("emissor", conta ?? $"pessoa-{++_pessoas}"), titularidade, funcao,
            Inicio.AddDays(dias.De), dias.Ate is { } ate ? Inicio.AddDays(ate) : null);
        if (registrada)
        {
            linha.Designar(Guid.NewGuid(), Guid.NewGuid(), new PessoaDaBanca("emissor", "autora"), Inicio);
        }
        else
        {
            linha.EscolhidaNaPortaria(Guid.NewGuid());
        }

        return linha;
    }

    private static ComposicaoDeclarada Exatos(int titulares, int suplentes = 0, bool presidencia = false, bool vice = false) =>
        new(titulares, titulares, suplentes, presidencia, vice);

    private IReadOnlyList<FieldError> Recusas(ComposicaoDeclarada declarada, params DesignacaoNaBanca[] linhas) =>
        new ComposicaoDaBanca(_banca, linhas, []).ConferirConfirmacao(new(declarada, new HashSet<Guid>(), null), Inicio.AddDays(Hoje));

    private IEnumerable<string> Codigos(ComposicaoDeclarada declarada, params DesignacaoNaBanca[] linhas) =>
        Recusas(declarada, linhas).Select(static recusa => recusa.Error.Code);

    [Fact]
    public void ConferirConfirmacao_SucessorNoDiaEmQueOAnteriorSai_Aceita() =>
        Codigos(Exatos(3), Titular(), Titular(), Titular(ate: 30, registrada: true), Titular(de: 30)).Should().BeEmpty();

    [Fact]
    public void ConferirConfirmacao_NovaPresidenciaDepoisDaAtual_Aceita() =>
        Codigos(Exatos(2, presidencia: true), Titular(), Presidencia(ate: 30), Presidencia(de: 30)).Should().BeEmpty();

    [Fact]
    public void ConferirConfirmacao_SucessorAntesDeOAnteriorSair_RecusaComOMaiorNumeroAoMesmoTempo()
    {
        IReadOnlyList<FieldError> recusas = Recusas(Exatos(3), Titular(), Titular(), Titular(ate: 31), Titular(de: 30));

        recusas.Should().ContainSingle().Which.Error.Message.Should().Contain("é 4").And.Contain("ao mesmo tempo");
    }

    [Fact]
    public void ConferirConfirmacao_TitularesQueNuncaEstaoJuntos_RecusaSoOMinimo()
    {
        IReadOnlyList<FieldError> recusas = Recusas(Exatos(3), Titular(10, 20), Titular(20, 30), Titular(30, 40));

        recusas.Should().ContainSingle().Which.Error.Code.Should().Be(ComposicaoDaBancaErrorCodes.TitularesForaDoDeclarado);
        recusas[0].Error.Message.Should().Contain("é 1");
    }

    [Fact]
    public void ConferirConfirmacao_BancaCompletaSoNoFuturo_Aceita() =>
        Codigos(Exatos(2), Titular(de: 20), Titular(de: 30)).Should().BeEmpty();

    [Fact]
    public void ConferirConfirmacao_TitularesAcimaSoNoFuturo_Recusa() =>
        Codigos(Exatos(2), Titular(), Titular(), Titular(de: 40)).Should().Equal(ComposicaoDaBancaErrorCodes.TitularesForaDoDeclarado);

    [Fact]
    public void ConferirConfirmacao_SuplentesPresidenciasOuVicesJuntosNoFuturo_Recusa()
    {
        Codigos(Exatos(1, suplentes: 1), Titular(), Suplente(de: 10), Suplente(de: 20))
            .Should().Equal(ComposicaoDaBancaErrorCodes.SuplentesAcimaDoDeclarado);
        Codigos(Exatos(2), Presidencia(), Presidencia(de: 20))
            .Should().Equal(ComposicaoDaBancaErrorCodes.PresidenciaForaDoDeclarado);
        Codigos(Exatos(2, vice: true), Vice(), Vice(de: 20))
            .Should().Equal(ComposicaoDaBancaErrorCodes.ViceForaDoDeclarado);
    }

    [Fact]
    public void ConferirConfirmacao_SuplentesPresidenciasOuVicesEmPeriodosSeguidos_Aceita()
    {
        Codigos(Exatos(1, suplentes: 1), Titular(), Suplente(ate: 20), Suplente(de: 20)).Should().BeEmpty();
        Codigos(Exatos(1, presidencia: true), Presidencia(ate: 20), Presidencia(de: 20)).Should().BeEmpty();
        Codigos(Exatos(1, vice: true), Vice(ate: 20), Vice(de: 20)).Should().BeEmpty();
    }

    [Fact]
    public void ConferirConfirmacao_PresidenciaQueNuncaEstaComOMinimo_Recusa() =>
        Codigos(Exatos(3, presidencia: true), Titular(ate: 10), Titular(ate: 10), Titular(ate: 10), Presidencia(de: 20), Titular(de: 20))
            .Should().Equal(ComposicaoDaBancaErrorCodes.PresidenciaForaDoDeclarado);

    // Sem o mínimo em momento nenhum, a recusa é a dos titulares; a da presidência só sai quando não há presidência alguma.
    [Fact]
    public void ConferirConfirmacao_MinimoNuncaAlcancadoComPresidencia_RecusaSoOsTitulares()
    {
        Codigos(Exatos(3, presidencia: true), Titular(), Presidencia()).Should().Equal(ComposicaoDaBancaErrorCodes.TitularesForaDoDeclarado);
        Codigos(Exatos(3, presidencia: true), Titular(), Titular()).Should().Equal(
            ComposicaoDaBancaErrorCodes.TitularesForaDoDeclarado, ComposicaoDaBancaErrorCodes.PresidenciaForaDoDeclarado);
    }

    [Fact]
    public void ConferirConfirmacao_TitularSoComABancaIncompleta_RecusaALinha()
    {
        DesignacaoNaBanca depois = Titular(de: 20);

        IReadOnlyList<FieldError> recusas = Recusas(Exatos(2), Titular(ate: 10), Titular(ate: 10), depois);

        recusas.Should().ContainSingle().Which.Error.Code.Should().Be("Banca.TitularForaDaBancaCompleta");
        recusas[0].Error.Message.Should().Contain(depois.Id.ToString());
    }

    [Fact]
    public void ConferirConfirmacao_DoisTitularesForaDaBancaCompleta_RecusaCadaUmaDasLinhas()
    {
        DesignacaoNaBanca primeiro = Titular(de: 20, ate: 30);
        DesignacaoNaBanca segundo = Titular(de: 30);

        IReadOnlyList<FieldError> recusas = Recusas(Exatos(2), Titular(ate: 10), Titular(ate: 10), primeiro, segundo);

        recusas.Should().HaveCount(2);
        recusas.Should().ContainSingle(recusa => recusa.Error.Message.Contains(primeiro.Id.ToString()));
        recusas.Should().ContainSingle(recusa => recusa.Error.Message.Contains(segundo.Id.ToString()));
    }

    [Fact]
    public void ConferirConfirmacao_TitularJaDesignadoForaDaBancaCompleta_Aceita() =>
        Codigos(Exatos(2), Titular(ate: 10), Titular(ate: 10), Titular(de: 20, registrada: true)).Should().BeEmpty();

    [Fact]
    public void ConferirConfirmacao_MesmaPessoaEmDoisPeriodos_NaoCompletaOMinimo() =>
        Codigos(Exatos(3), Titular(), Titular(ate: 10, conta: "ivone"), Titular(de: 20, conta: "ivone"))
            .Should().Equal(ComposicaoDaBancaErrorCodes.TitularesForaDoDeclarado);

    [Fact]
    public void ConferirConfirmacao_MesmaPessoaEmDoisPeriodos_NaoPassaDoMaximo() =>
        Codigos(Exatos(3), Titular(), Titular(), Titular(ate: 10, conta: "ivone"), Titular(de: 20, conta: "ivone")).Should().BeEmpty();

    [Fact]
    public void ConferirConfirmacao_MesmaPessoaEmDuasDesignacoesAoMesmoTempo_ContaUmaVez()
    {
        Codigos(Exatos(2), Titular(), Titular(6, 20, conta: "ivone"), Titular(6, 20, conta: "ivone")).Should().BeEmpty();
        Recusas(Exatos(3), Titular(), Titular(6, 20, conta: "ivone"), Titular(6, 20, conta: "ivone"))
            .Should().ContainSingle().Which.Error.Message.Should().Contain("é 2");
    }

    [Fact]
    public void ConferirConfirmacao_LinhaEmMontagemJaTerminada_NaoContaERecusaOTitular()
    {
        Codigos(Exatos(2), Titular(), Titular(), Titular(ate: 3)).Should().Equal("Banca.TitularForaDaBancaCompleta");
        Codigos(Exatos(2), Titular(), Titular(ate: 3)).Should().Equal(ComposicaoDaBancaErrorCodes.TitularesForaDoDeclarado);
        Codigos(Exatos(1), Titular(), Suplente(ate: 3)).Should().BeEmpty();
    }

    [Fact]
    public void ConferirConfirmacao_ExcessoSoAntesDaConferencia_Aceita() =>
        Codigos(Exatos(1, suplentes: 1), Titular(), Suplente(), Suplente(ate: Hoje)).Should().BeEmpty();

    [Fact]
    public void ConferirConfirmacao_InicioNoInstanteContaEFimNele_NaoConta() =>
        Codigos(Exatos(2), Titular(), Titular(de: Hoje), Titular(ate: Hoje, registrada: true)).Should().BeEmpty();

    [Fact]
    public void ConferirConfirmacao_VariasRecusas_TitularForaDaBancaCompletaSaiDepoisDoConjunto()
    {
        Codigos(Exatos(2), Titular(), Titular(), Suplente(), Vice(de: 10, ate: 10 + 1), Titular(ate: 3))
            .Should().Equal(
                ComposicaoDaBancaErrorCodes.TitularesForaDoDeclarado,
                ComposicaoDaBancaErrorCodes.SuplentesAcimaDoDeclarado,
                ComposicaoDaBancaErrorCodes.ViceForaDoDeclarado,
                "Banca.TitularForaDaBancaCompleta");
    }
}
