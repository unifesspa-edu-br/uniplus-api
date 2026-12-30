namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Portarias;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class PortariaComPessoasTests
{
    private static readonly DateOnly Hoje = new(2026, 1, 10);
    private static readonly DateTimeOffset Agora = new(2026, 1, 10, 12, 0, 0, TimeSpan.Zero);
    private static readonly PessoaDaBanca Autora = new("https://emissor", "autora");
    private static readonly PessoaDaBanca Pessoa = new("https://emissor", "conta-1", "Fernanda Drumond");
    private static readonly Guid Analise = Guid.NewGuid();
    private static readonly Guid OutraAnalise = Guid.NewGuid();
    private static readonly RestricoesDaAlteracao SemRestricao = new(false, new HashSet<Guid>(), new Dictionary<Guid, Guid>());

    [Fact]
    public void Cadastrar_DadosValidos_GuardaNumeroNormalizadoDataEAnalises()
    {
        PortariaDeDesignacao portaria = Portaria();

        (portaria.Numero, portaria.Data).Should().Be(("PORTARIA 12/2026", (DateOnly?)Hoje));
        portaria.Analises.Select(a => a.AnaliseId).Should().Equal(Analise);
    }

    [Fact]
    public void Cadastrar_SemNumeroComDataFuturaESemAnalise_DevolveAsTresRecusas()
    {
        Result<PortariaDeDesignacao> resultado = PortariaDeDesignacao.Cadastrar(Guid.NewGuid(), new(" ", Hoje.AddDays(1), []), Hoje);

        resultado.Errors.Select(e => e.Error.Code).Should().Equal(
            PortariaErrorCodes.NumeroInvalido, PortariaErrorCodes.DataInvalida, PortariaErrorCodes.AnaliseInvalida);
    }

    [Fact]
    public void Alterar_ComNumeroEDataFixos_RecusaATrocaDoNumero()
    {
        PortariaDeDesignacao portaria = Portaria();

        Result resultado = portaria.Alterar(new("13/2026", Hoje, [Analise]), SemRestricao with { NumeroEDataFixos = true }, Hoje);

        resultado.Errors.Select(e => e.Error.Code).Should().Equal(PortariaErrorCodes.NumeroEDataNaoMudam);
        portaria.Numero.Should().Be("PORTARIA 12/2026");
    }

    [Fact]
    public void Alterar_RetirandoAnaliseEmUso_Recusa()
    {
        PortariaDeDesignacao portaria = Portaria();

        Result resultado = portaria.Alterar(
            new(portaria.Numero, Hoje, [OutraAnalise]), SemRestricao with { AnalisesEmUso = new HashSet<Guid> { Analise } }, Hoje);

        resultado.Errors.Select(e => e.Error.Code).Should().Equal(PortariaErrorCodes.AnaliseEmUso);
    }

    [Fact]
    public void Alterar_ComNumeroInvalidoETirandoAnaliseEmUso_DevolveAsDuasRecusas()
    {
        PortariaDeDesignacao portaria = Portaria();

        Result resultado = portaria.Alterar(
            new(" ", Hoje, [OutraAnalise]), SemRestricao with { AnalisesEmUso = new HashSet<Guid> { Analise } }, Hoje);

        resultado.Errors.Select(e => e.Error.Code).Should().Equal(PortariaErrorCodes.NumeroInvalido, PortariaErrorCodes.AnaliseEmUso);
    }

    [Fact]
    public void Alterar_ComDataFuturaNumeroFixoTrocadoEAnaliseEmUso_AcumulaRecusasSemAlterarPortaria()
    {
        PortariaDeDesignacao portaria = Portaria();
        PessoaDaPortaria pessoa = portaria.Incluir(Inclusao(Guid.NewGuid())).Value!;
        RestricoesDaAlteracao restricoes = new(true, new HashSet<Guid> { Analise }, new Dictionary<Guid, Guid> { [Analise] = OutraAnalise });

        Result resultado = portaria.Alterar(new("13/2026", Hoje.AddDays(1), [OutraAnalise]), restricoes, Hoje);

        resultado.Errors.Select(e => e.Error.Code).Should().Equal(
            PortariaErrorCodes.DataInvalida, PortariaErrorCodes.NumeroEDataNaoMudam, PortariaErrorCodes.AnaliseEmUso);
        (portaria.Numero, portaria.Data).Should().Be(("PORTARIA 12/2026", (DateOnly?)Hoje));
        portaria.Analises.Select(a => a.AnaliseId).Should().Equal(Analise);
        portaria.Pessoas.Should().ContainSingle().Which.Should().BeSameAs(pessoa);
        pessoa.AnaliseId.Should().Be(Analise);
    }

    [Fact]
    public void Alterar_ComNumeroInvalidoEDataFutura_NumeroFixoNaoGeraRecusaDeTroca()
    {
        PortariaDeDesignacao portaria = Portaria();

        Result resultado = portaria.Alterar(new(" ", Hoje.AddDays(1), []), SemRestricao with { NumeroEDataFixos = true }, Hoje);

        resultado.Errors.Select(e => e.Error.Code).Should().Equal(
            PortariaErrorCodes.NumeroInvalido, PortariaErrorCodes.DataInvalida, PortariaErrorCodes.AnaliseInvalida);
        (portaria.Numero, portaria.Data).Should().Be(("PORTARIA 12/2026", (DateOnly?)Hoje));
        portaria.Analises.Select(a => a.AnaliseId).Should().Equal(Analise);
    }

    [Theory]
    [InlineData(" ", -1, "numero", new[] { PortariaErrorCodes.NumeroInvalido, PortariaErrorCodes.NumeroEDataNaoMudam })]
    [InlineData("13/2026", 1, "numero", new[] { PortariaErrorCodes.DataInvalida, PortariaErrorCodes.NumeroEDataNaoMudam })]
    [InlineData(" ", 1, "data", new[] { PortariaErrorCodes.NumeroInvalido, PortariaErrorCodes.DataInvalida })]
    [InlineData("13/2026", -1, "numero", new[] { PortariaErrorCodes.NumeroEDataNaoMudam })]
    public void Alterar_NumeroEDataFixos_ConfereCadaValorValidoSemMutar(string numero, int dias, string campo, string[] codigos)
    {
        PortariaDeDesignacao portaria = Portaria();
        PessoaDaPortaria pessoa = portaria.Incluir(Inclusao(Guid.NewGuid())).Value!;

        Result resultado = portaria.Alterar(new(numero, Hoje.AddDays(dias), [Analise]), SemRestricao with { NumeroEDataFixos = true }, Hoje);

        resultado.Errors.Select(e => e.Error.Code).Should().Equal(codigos);
        resultado.Errors[^1].Field.Should().Be(campo);
        (portaria.Numero, portaria.Data).Should().Be(("PORTARIA 12/2026", (DateOnly?)Hoje));
        portaria.Analises.Select(a => a.AnaliseId).Should().Equal(Analise);
        portaria.Pessoas.Should().ContainSingle().Which.Should().BeSameAs(pessoa);
        pessoa.AnaliseId.Should().Be(Analise);
    }

    [Fact]
    public void Alterar_TrocandoAAnalise_PassaAsPessoasParaASubstituta()
    {
        PortariaDeDesignacao portaria = Portaria();
        PessoaDaPortaria pessoa = portaria.Incluir(Inclusao(Guid.NewGuid())).Value!;
        RestricoesDaAlteracao restricoes = SemRestricao with { AnalisesSubstitutas = new Dictionary<Guid, Guid> { [Analise] = OutraAnalise } };

        portaria.Alterar(new(portaria.Numero, Hoje, [OutraAnalise]), restricoes, Hoje).IsSuccess.Should().BeTrue();

        pessoa.AnaliseId.Should().Be(OutraAnalise);
        portaria.Analises.Select(a => a.AnaliseId).Should().Equal(OutraAnalise);
    }

    [Fact]
    public void Incluir_QuemJaConsta_Recusa_EQuemFoiRetiradoVoltaNoMesmoRegistro()
    {
        PortariaDeDesignacao portaria = Portaria();
        PessoaDaPortaria pessoa = portaria.Incluir(Inclusao(Guid.NewGuid())).Value!;
        portaria.Incluir(Inclusao(Guid.NewGuid())).Error!.Code.Should().Be(PortariaErrorCodes.PessoaJaConsta);
        portaria.Retirar(pessoa.Id, Autora, Agora).IsSuccess.Should().BeTrue();

        Guid termoNovo = Guid.NewGuid();
        PessoaDaPortaria reaberta = portaria.Incluir(Inclusao(termoNovo)).Value!;

        reaberta.Should().BeSameAs(pessoa);
        (reaberta.TermoId, reaberta.Retirada).Should().Be(((Guid?)termoNovo, false));
        portaria.Pessoas.Should().ContainSingle();
    }

    [Fact]
    public void Incluir_AnaliseForaDaPortaria_Recusa() =>
        Portaria().Incluir(new(Pessoa, Guid.NewGuid(), OutraAnalise, Autora, Agora)).Error!.Code
            .Should().Be(PortariaErrorCodes.NaoSeAplicaAAnalise);

    [Fact]
    public void Remover_ApagaORegistro_ERetirarDeNovoRespondeQueFoiRetirada()
    {
        PortariaDeDesignacao portaria = Portaria();
        PessoaDaPortaria pessoa = portaria.Incluir(Inclusao(Guid.NewGuid())).Value!;
        portaria.Retirar(pessoa.Id, Autora, Agora);

        portaria.Retirar(pessoa.Id, Autora, Agora).Error!.Code.Should().Be(PortariaErrorCodes.PessoaRetirada);
        portaria.Remover(Guid.NewGuid()).Error!.Code.Should().Be(PortariaErrorCodes.PessoaNaoEncontrada);

        portaria.Incluir(Inclusao(Guid.NewGuid()));
        portaria.Remover(pessoa.Id).IsSuccess.Should().BeTrue();
        portaria.Pessoas.Should().BeEmpty();
    }

    [Fact]
    public void TrocarTermo_SomenteQuandoOAtualPodeSerSubstituido()
    {
        PortariaDeDesignacao portaria = Portaria();
        TermoAssinadoDaBanca termo = Termo(portaria);
        PessoaDaPortaria pessoa = portaria.Incluir(Inclusao(termo.Id)).Value!;

        portaria.TrocarTermo(pessoa.Id, Guid.NewGuid(), termo).Error!.Code.Should().Be(PortariaErrorCodes.TermoNaoSubstituivel);
        termo.RegistrarReenvioNecessario();
        portaria.TrocarTermo(pessoa.Id, Guid.NewGuid(), termo).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void ConferirEscolha_ComTermoVerificado_DevolveAPessoa()
    {
        PortariaDeDesignacao portaria = Portaria();
        TermoAssinadoDaBanca termo = Termo(portaria);
        PessoaDaPortaria pessoa = portaria.Incluir(Inclusao(termo.Id)).Value!;
        portaria.ConferirEscolha(pessoa.Id, Analise, termo).Errors.Select(e => e.Error.Code)
            .Should().Equal(PortariaErrorCodes.TermoEmVerificacao);

        termo.RegistrarVerificado(100, new string('a', 64), Agora, termo.ChaveDefinitivaPrevista);

        portaria.ConferirEscolha(pessoa.Id, Analise, termo).Value.Should().BeSameAs(pessoa);
    }

    [Fact]
    public void ConferirEscolha_ParaOutraAnaliseCobertaPelaPortaria_PreservaAAnaliseDeInclusao()
    {
        PortariaDeDesignacao portaria = PortariaDeDesignacao.Cadastrar(
            Guid.NewGuid(), new("Portaria 12/2026", Hoje, [Analise, OutraAnalise]), Hoje).Value!;
        TermoAssinadoDaBanca termo = Termo(portaria);
        PessoaDaPortaria pessoa = portaria.Incluir(Inclusao(termo.Id)).Value!;
        termo.RegistrarVerificado(100, new string('a', 64), Agora, termo.ChaveDefinitivaPrevista);

        Result<PessoaDaPortaria> escolha = portaria.ConferirEscolha(pessoa.Id, OutraAnalise, termo);

        escolha.IsSuccess.Should().BeTrue();
        escolha.Value.Should().BeSameAs(pessoa);
        pessoa.AnaliseId.Should().Be(Analise);
    }

    [Fact]
    public void ConferirEscolha_RetiradaDeOutraAnaliseESemTermo_DevolveAsTresRecusas()
    {
        PortariaDeDesignacao portaria = Portaria();
        PessoaDaPortaria pessoa = portaria.Incluir(Inclusao(Guid.NewGuid())).Value!;
        portaria.Retirar(pessoa.Id, Autora, Agora);

        portaria.ConferirEscolha(pessoa.Id, OutraAnalise, termo: null).Errors.Select(e => e.Error.Code).Should().Equal(
            PortariaErrorCodes.PessoaRetirada, PortariaErrorCodes.NaoSeAplicaAAnalise, PortariaErrorCodes.TermoAusente);
    }

    [Fact]
    public void ContatoInformado_Invalido_DevolveAsDuasRecusas() =>
        ContatoInformado.Criar("123", "sem-arroba").Errors.Select(e => e.Error.Code).Should().Equal(
            PortariaErrorCodes.TelefoneInvalido, PortariaErrorCodes.EmailDeContatoInvalido);

    private static PortariaDeDesignacao Portaria() =>
        PortariaDeDesignacao.Cadastrar(Guid.NewGuid(), new("Portaria  12/2026", Hoje, [Analise]), Hoje).Value!;

    private static InclusaoNaPortaria Inclusao(Guid termoId) => new(Pessoa, termoId, Analise, Autora, Agora);

    private static TermoAssinadoDaBanca Termo(PortariaDeDesignacao portaria)
    {
        PedidoDeEnvioDoTermo pedido = new(portaria.ProcessoSeletivoId, portaria.Id, 100, Agora.AddHours(1), Autora);
        TermoAssinadoDaBanca termo = TermoAssinadoDaBanca.IniciarPendente(pedido).Value!;
        termo.EnviarParaVerificacao(portaria.Id, Pessoa, "etiqueta", Agora);
        return termo;
    }
}
