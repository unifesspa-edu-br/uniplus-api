namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Banca = Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas.AtuacaoEmBancaParalela.BancaResolvida;
using Titulares = Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas.AtuacaoEmBancaParalela.ContextoDosTitulares;

/// <summary>
/// A confirmação confere as linhas em montagem e as registradas contra o que a banca declara (UNI-REQ-0276 e UNI-REQ-0477;
/// Emenda 13 da ADR-0158) e designa todas no mesmo instante.
/// </summary>
public sealed class ConfirmacaoDaComposicaoTests
{
    private static readonly DateTimeOffset Inicio = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static PessoaDaBanca Autora => new("emissor", "autora");
    private readonly Guid _banca = Guid.NewGuid();
    private int _pessoas;

    private DesignacaoNaBanca Linha(TitularidadeNaBanca titularidade = TitularidadeNaBanca.Titular, FuncaoNaBanca funcao = FuncaoNaBanca.Integrante,
        bool registrada = false, int? fim = null)
    {
        PessoaDaBanca pessoa = new("emissor", $"pessoa-{++_pessoas}");
        DesignacaoNaBanca linha = DesignacaoNaBanca.Criar(_banca, pessoa, titularidade, funcao, Inicio, fim is null ? null : Inicio.AddDays(fim.Value));
        if (registrada) { linha.Designar(Guid.NewGuid(), Guid.NewGuid(), Autora, Inicio); }
        else { linha.EscolhidaNaPortaria(Guid.NewGuid()); }
        return linha;
    }

    private IReadOnlyList<string> Codigos(IEnumerable<DesignacaoNaBanca> linhas, ComposicaoDeclarada? declarada, int dia = 5,
        IReadOnlySet<Guid>? impedidas = null, Titulares? titulares = null) =>
        [.. new ComposicaoDaBanca(_banca, linhas, []).ConferirConfirmacao(new(declarada, impedidas ?? new HashSet<Guid>(), titulares), Inicio.AddDays(dia))
            .Select(e => e.Error.Code)];

    private static ComposicaoDeclarada Exatos(int titulares, int suplentes = 0, bool presidencia = true, bool vice = false) =>
        new(titulares, titulares, suplentes, presidencia, vice);

    private DesignacaoNaBanca[] TresTitularesComPresidencia() =>
        [Linha(funcao: FuncaoNaBanca.Presidencia), Linha(), Linha()];

    [Fact]
    public void ConferirConfirmacao_TitularesNoNumeroExato_Aceita() =>
        Codigos(TresTitularesComPresidencia(), Exatos(3)).Should().BeEmpty();

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void ConferirConfirmacao_TitularesForaDoNumeroExato_Recusa(int titulares) =>
        Codigos([Linha(funcao: FuncaoNaBanca.Presidencia), .. Enumerable.Range(1, titulares - 1).Select(_ => Linha())], Exatos(3))
            .Should().Equal(ComposicaoDaBancaErrorCodes.TitularesForaDoDeclarado);

    [Theory]
    [InlineData(1, true)]
    [InlineData(3, true)]
    [InlineData(4, false)]
    public void ConferirConfirmacao_TitularesNaFaixaInclusiva_AceitaOsLimites(int titulares, bool aceita) =>
        Codigos([Linha(funcao: FuncaoNaBanca.Presidencia), .. Enumerable.Range(1, titulares - 1).Select(_ => Linha())], new(1, 3, 0, true, false))
            .Should().Equal(aceita ? [] : [ComposicaoDaBancaErrorCodes.TitularesForaDoDeclarado]);

    [Fact]
    public void ConferirConfirmacao_FaixaDeUmTitular_NaoAceitaZero() =>
        Codigos([Linha(TitularidadeNaBanca.Suplente)], new(1, 3, 1, false, false)).Should().Equal(ComposicaoDaBancaErrorCodes.TitularesForaDoDeclarado);

    [Theory]
    [InlineData(0, 0)]
    [InlineData(0, 2)]
    [InlineData(2, 2)]
    public void ConferirConfirmacao_SuplentesAteOMaximoDeclarado_AceitaInclusiveZero(int suplentes, int maximo) =>
        Codigos([.. TresTitularesComPresidencia(), .. Enumerable.Range(0, suplentes).Select(_ => Linha(TitularidadeNaBanca.Suplente))], Exatos(3, maximo))
            .Should().BeEmpty();

    [Fact]
    public void ConferirConfirmacao_SuplentesAcimaDoMaximo_Recusa() =>
        Codigos([.. TresTitularesComPresidencia(), Linha(TitularidadeNaBanca.Suplente), Linha(TitularidadeNaBanca.Suplente)], Exatos(3, 1))
            .Should().Equal(ComposicaoDaBancaErrorCodes.SuplentesAcimaDoDeclarado);

    [Theory]
    [InlineData(true, 0, false)]
    [InlineData(true, 1, true)]
    [InlineData(true, 2, false)]
    [InlineData(false, 0, true)]
    [InlineData(false, 1, true)]
    [InlineData(false, 2, false)]
    public void ConferirConfirmacao_Presidencia_ExigidaOuDispensada(bool exige, int presidencias, bool aceita) =>
        Codigos([.. Enumerable.Range(0, presidencias).Select(_ => Linha(funcao: FuncaoNaBanca.Presidencia)), .. Enumerable.Range(0, 3 - presidencias).Select(_ => Linha())],
            Exatos(3, presidencia: exige)).Should().Equal(aceita ? [] : [ComposicaoDaBancaErrorCodes.PresidenciaForaDoDeclarado]);

    [Theory]
    [InlineData(false, 0, true)]
    [InlineData(false, 1, false)]
    [InlineData(true, 0, true)]
    [InlineData(true, 1, true)]
    [InlineData(true, 2, false)]
    public void ConferirConfirmacao_Vice_SoQuandoDeclaradoENoMaximoUm(bool admite, int vices, bool aceita) =>
        Codigos([Linha(funcao: FuncaoNaBanca.Presidencia), .. Enumerable.Range(0, vices).Select(_ => Linha(funcao: FuncaoNaBanca.VicePresidencia)), .. Enumerable.Range(0, 2 - vices).Select(_ => Linha())],
            Exatos(3, vice: admite)).Should().Equal(aceita ? [] : [ComposicaoDaBancaErrorCodes.ViceForaDoDeclarado]);

    [Fact]
    public void ConferirConfirmacao_SemLinhaEmMontagem_RecusaMesmoComARegistradaConforme() =>
        Codigos([Linha(funcao: FuncaoNaBanca.Presidencia, registrada: true), Linha(registrada: true), Linha(registrada: true)], Exatos(3))
            .Should().Equal(ComposicaoDaBancaErrorCodes.SemDesignacaoEmMontagem);

    [Fact]
    public void ConferirConfirmacao_ConjuntoSomaRegistradasVigentesEEmMontagem()
    {
        DesignacaoNaBanca[] linhas = [Linha(funcao: FuncaoNaBanca.Presidencia, registrada: true), Linha(registrada: true), Linha()];
        Codigos(linhas, Exatos(3)).Should().BeEmpty();
    }

    [Fact]
    public void ConferirConfirmacao_RegistradaJaEncerrada_NaoContaNoConjunto() =>
        Codigos([Linha(funcao: FuncaoNaBanca.Presidencia, registrada: true), Linha(registrada: true, fim: 2), Linha()], Exatos(3), dia: 5)
            .Should().Equal(ComposicaoDaBancaErrorCodes.TitularesForaDoDeclarado);

    [Fact]
    public void ConferirConfirmacao_RegistradaRevogada_NaoContaNoConjunto()
    {
        DesignacaoNaBanca revogada = Linha(registrada: true);
        revogada.Revogar(Autora, Inicio.AddDays(1)).IsSuccess.Should().BeTrue();
        Codigos([Linha(funcao: FuncaoNaBanca.Presidencia), revogada, Linha()], Exatos(3)).Should().Equal(ComposicaoDaBancaErrorCodes.TitularesForaDoDeclarado);
    }

    [Fact]
    public void ConferirConfirmacao_SemDeclaracaoPublicada_NaoConfereComposicaoMasConfereAInscricao()
    {
        DesignacaoNaBanca[] linhas = [Linha(), Linha()];
        Codigos(linhas, null, impedidas: new HashSet<Guid> { linhas[1].Id }).Should().Equal(ComposicaoDaBancaErrorCodes.ImpedidaPorInscricaoNoProcesso);
    }

    [Fact]
    public void ConferirConfirmacao_LinhaComInscricaoEnviada_RecusaUmaVezPorLinha()
    {
        DesignacaoNaBanca[] linhas = [.. TresTitularesComPresidencia()];
        Codigos(linhas, Exatos(3), impedidas: new HashSet<Guid> { linhas[0].Id, linhas[2].Id })
            .Should().Equal(ComposicaoDaBancaErrorCodes.ImpedidaPorInscricaoNoProcesso, ComposicaoDaBancaErrorCodes.ImpedidaPorInscricaoNoProcesso);
    }

    [Fact]
    public void ConferirConfirmacao_TitularQueJaETitularEmBancaParalela_RecusaSoAquelaLinha()
    {
        DesignacaoNaBanca[] linhas = [.. TresTitularesComPresidencia()];
        Codigos(linhas, Exatos(3), titulares: ContextoComTitular(linhas[1].Pessoa, TipoDeBanca.AnaliseDocumental))
            .Should().Equal(ComposicaoDaBancaErrorCodes.TitularEmBancaParalela);
    }

    [Theory]
    [InlineData(false, "Uma das pessoas titulares já atua na banca «Banca de análise», que faz a mesma análise. Ela só pode atuar nas duas se os períodos de trabalho cadastrados das duas não coincidirem.")]
    [InlineData(true, "Há pessoa titular que já atua nas bancas «Banca de análise» e «Outra banca», que fazem a mesma análise. Ela só pode atuar em todas se os períodos de trabalho cadastrados não coincidirem.")]
    public void ConferirConfirmacao_DuasTitularesEmBancasParalelas_EmiteUmaRecusa(bool bancasDiferentes, string mensagem)
    {
        DesignacaoNaBanca[] linhas = [.. TresTitularesComPresidencia().OrderBy(linha => linha.CreatedAt).ThenBy(linha => linha.Id)];
        Titulares contexto = ContextoComTitular(linhas[0].Pessoa, TipoDeBanca.AnaliseDocumental);
        AtuacaoEmBancaParalela.Atuacao primeira = contexto.EmOutrasBancas[0].Atuacao;
        Banca outra = bancasDiferentes ? primeira.Banca with { BancaId = Guid.NewGuid() } : primeira.Banca;
        Titulares comDuas = contexto with
        {
            EmOutrasBancas = [contexto.EmOutrasBancas[0], new(linhas[1].Pessoa, primeira with { Banca = outra })],
            Nomes = new Dictionary<Guid, string>(contexto.Nomes) { [outra.BancaId] = bancasDiferentes ? "Outra banca" : "Banca de análise" }
        };
        FieldError erro = new ComposicaoDaBanca(_banca, linhas, []).ConferirConfirmacao(new(Exatos(3), new HashSet<Guid>(), comDuas), Inicio.AddDays(5))
            .Should().ContainSingle().Which;
        erro.Error.Code.Should().Be(ComposicaoDaBancaErrorCodes.TitularEmBancaParalela);
        erro.Error.Message.Should().Be(mensagem);
    }

    [Fact]
    public void ConferirConfirmacao_SuplenteComumEmBancaParalela_Aceita()
    {
        DesignacaoNaBanca[] linhas = [.. TresTitularesComPresidencia(), Linha(TitularidadeNaBanca.Suplente)];
        Codigos(linhas, Exatos(3, 1), titulares: ContextoComTitular(linhas[3].Pessoa, TipoDeBanca.AnaliseDocumental)).Should().BeEmpty();
    }

    [Fact]
    public void ConferirConfirmacao_TitularEmBancaDeOutroTipo_Aceita()
    {
        DesignacaoNaBanca[] linhas = [.. TresTitularesComPresidencia()];
        Codigos(linhas, Exatos(3), titulares: ContextoComTitular(linhas[1].Pessoa, TipoDeBanca.AnaliseDeRecursos)).Should().BeEmpty();
    }

    [Fact]
    public void ConferirConfirmacao_TitularEmBancaDeOutraCompetencia_Aceita()
    {
        DesignacaoNaBanca[] linhas = [.. TresTitularesComPresidencia()];
        Titulares titulares = ContextoComTitular(linhas[1].Pessoa, TipoDeBanca.AnaliseDocumental, new FiltroDeModalidades(true, ["AC"]));
        Codigos(linhas, Exatos(3), titulares: titulares).Should().BeEmpty();
    }

    [Fact]
    public void ConferirConfirmacao_TitularEmOutraBancaQueTerminaAntes_Aceita()
    {
        DesignacaoNaBanca[] linhas = [Linha(funcao: FuncaoNaBanca.Presidencia), Linha(), Linha()];
        Titulares titulares = ContextoComTitular(linhas[1].Pessoa, TipoDeBanca.AnaliseDocumental, fim: 0);
        Codigos(linhas, Exatos(3), titulares: titulares).Should().BeEmpty();
    }

    [Fact]
    public void ConferirConfirmacao_TodasAsRecusasComLinhas_SaiNaOrdemDaConferencia()
    {
        DesignacaoNaBanca[] linhas = [Linha(), Linha(), Linha(TitularidadeNaBanca.Suplente), Linha(funcao: FuncaoNaBanca.VicePresidencia), Linha(funcao: FuncaoNaBanca.VicePresidencia)];
        Titulares titulares = ContextoComTitular(linhas[1].Pessoa, TipoDeBanca.AnaliseDocumental);
        Codigos(linhas, Exatos(1, 0), impedidas: new HashSet<Guid> { linhas[0].Id }, titulares: titulares).Should().Equal(
            ComposicaoDaBancaErrorCodes.TitularesForaDoDeclarado, ComposicaoDaBancaErrorCodes.SuplentesAcimaDoDeclarado,
            ComposicaoDaBancaErrorCodes.PresidenciaForaDoDeclarado, ComposicaoDaBancaErrorCodes.ViceForaDoDeclarado,
            ComposicaoDaBancaErrorCodes.ImpedidaPorInscricaoNoProcesso, ComposicaoDaBancaErrorCodes.TitularEmBancaParalela);
    }

    [Fact]
    public void ConferirConfirmacao_TodasAsRecusasSemLinhas_SaiNaOrdemDaConferencia() =>
        Codigos([Linha(TitularidadeNaBanca.Suplente, registrada: true), Linha(TitularidadeNaBanca.Suplente, registrada: true), Linha(funcao: FuncaoNaBanca.VicePresidencia, registrada: true)],
            Exatos(2, 0)).Should().Equal(ComposicaoDaBancaErrorCodes.SemDesignacaoEmMontagem, ComposicaoDaBancaErrorCodes.TitularesForaDoDeclarado,
            ComposicaoDaBancaErrorCodes.SuplentesAcimaDoDeclarado, ComposicaoDaBancaErrorCodes.PresidenciaForaDoDeclarado, ComposicaoDaBancaErrorCodes.ViceForaDoDeclarado);

    [Fact]
    public void Confirmar_DesignaCadaLinhaPelaPortariaDela_NoMesmoInstanteEVersao()
    {
        DesignacaoNaBanca[] linhas = [.. TresTitularesComPresidencia()];
        ComposicaoDaBanca composicao = new(_banca, linhas, []);
        Guid?[] portarias = [.. linhas.Select(l => l.PortariaId)];
        Guid versao = Guid.NewGuid();

        composicao.Confirmar(versao, Autora, Inicio.AddDays(3));

        linhas.Select(l => l.PortariaId).Should().Equal(portarias);
        linhas.Should().OnlyContain(l => l.VersaoConfiguracaoId == versao && l.DesignadaEm == Inicio.AddDays(3));
        linhas.Should().OnlyContain(l => l.DesignadaPorEmissor == "emissor" && l.DesignadaPorContaId == "autora");
    }

    [Fact]
    public void Confirmar_Repetida_NaoAlteraOQueJaFoiDesignadoEJaNaoTemOQueConfirmar()
    {
        DesignacaoNaBanca[] linhas = [.. TresTitularesComPresidencia()];
        ComposicaoDaBanca composicao = new(_banca, linhas, []);
        composicao.Confirmar(Guid.NewGuid(), Autora, Inicio);

        composicao.Confirmar(Guid.NewGuid(), Autora, Inicio.AddDays(9));

        linhas.Should().OnlyContain(l => l.DesignadaEm == Inicio);
        composicao.ConferirConfirmacao(new(Exatos(3), new HashSet<Guid>(), null), Inicio.AddDays(9)).Select(e => e.Error.Code)
            .Should().Equal(ComposicaoDaBancaErrorCodes.SemDesignacaoEmMontagem);
    }

    [Fact]
    public void ConferirConfirmacao_LinhaSemPortaria_Recusa()
    {
        DesignacaoNaBanca semPortaria = DesignacaoNaBanca.Criar(
            _banca, new("emissor", "sem-portaria"), TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, Inicio);

        Codigos([semPortaria], declarada: null).Should().Equal(PortariaErrorCodes.DesignacaoSemPortaria);
    }

    [Fact]
    public void De_DeclaracaoExataOuEmFaixa_GuardaOsLimitesDeTitularesEOMaximoDeSuplentes()
    {
        ComposicaoDeclarada.De(PapelDaBanca.AvaliaOMerito, RegraExata(3, 2)).Should().Be(new ComposicaoDeclarada(3, 3, 2, true, false));
        ComposicaoDeclarada.De(PapelDaBanca.AvaliaOMerito, RegraEmFaixa(2, 4, vice: true)).Should().Be(new ComposicaoDeclarada(2, 4, 1, true, true));
    }

    [Fact]
    public void De_PapelDePreAnalise_DispensaAPresidencia() =>
        ComposicaoDeclarada.De(PapelDaBanca.ConfereEPedeReenvio, RegraExata(2, 0))!.ExigePresidencia.Should().BeFalse();

    [Fact]
    public void De_SemRegraDeDeliberacaoPublicada_NaoDeclaraComposicao() => ComposicaoDeclarada.De(PapelDaBanca.AvaliaOMerito, null).Should().BeNull();

    private static RegraDeDeliberacao RegraExata(int titulares, int suplentes) =>
        RegraDeDeliberacao.Criar(new DeclaracaoDaDeliberacao(ModoDeDeliberacao.ColegiadaComVotacao.Codigo(), titulares, suplentes,
            new(2, CriterioDeVotacao.MaioriaSimples.Codigo(), DesempateDaVotacao.VotoDaPresidencia.Codigo(),
                EncerramentoDaVotacao.PresidenciaNoQuorum.Codigo(), null))).Value!;

    private static RegraDeDeliberacao RegraEmFaixa(int minimo, int maximo, bool vice) =>
        RegraDeDeliberacao.Criar(new DeclaracaoDaDeliberacao(ModoDeDeliberacao.AtoIndividual.Codigo(), null, 1,
            new(null, null, null, null, null), new(minimo, maximo), vice)).Value!;

    private Titulares ContextoComTitular(PessoaDaBanca pessoa, TipoDeBanca tipoDaOutra, FiltroDeModalidades? filtro = null, int? fim = null)
    {
        Guid fase = Guid.NewGuid();
        Banca atual = new(_banca, fase, null, TipoDeBanca.AnaliseDocumental, new FiltroDeModalidades(true, ["PPI"]));
        Banca outra = atual with { BancaId = Guid.NewGuid(), Tipo = tipoDaOutra, Filtro = filtro ?? new FiltroDeModalidades(true, ["PPI"]) };
        return new(atual, [new(pessoa, new(outra, Inicio, fim is null ? null : Inicio.AddDays(fim.Value)))])
        { Nomes = new Dictionary<Guid, string> { [outra.BancaId] = "Banca de análise" } };
    }
}
