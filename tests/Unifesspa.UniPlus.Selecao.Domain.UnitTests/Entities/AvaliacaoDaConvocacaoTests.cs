namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class AvaliacaoDaConvocacaoTests
{
    private static readonly DateTimeOffset Instante = new(2027, 2, 2, 12, 0, 0, TimeSpan.Zero);

    private static readonly PessoaDaBanca Presidencia = new("emissor-da-presidencia", "presidencia");
    private static readonly TextoSensivelCifrado Justificativa = TextoSensivelCifrado.Reidratar([1, 2, 3]);

    private static AvaliacaoDaConvocacao Avaliacao() => AvaliacaoDaConvocacao.Do(EncaminhamentoDaConvocacao.Criar(
        new(Guid.CreateVersion7(), NumeroDaChamada.Criar(1).Value!, Guid.CreateVersion7(), Guid.CreateVersion7()),
        new(Guid.CreateVersion7(), Guid.CreateVersion7(), "LB_Q"), Guid.CreateVersion7(), Guid.CreateVersion7(), Instante));

    private static DesignacaoNaBanca Designacao(string conta) => DesignacaoNaBanca.Criar(Guid.CreateVersion7(),
        new PessoaDaBanca("emissor-de-teste", conta), TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, Instante);

    [Fact]
    public void Do_EncaminhamentoNovo_FicaSemAvaliador()
    {
        AvaliacaoDaConvocacao avaliacao = Avaliacao();

        avaliacao.DesignacaoId.Should().BeNull();
        avaliacao.AtribuicaoVigenteId.Should().BeNull();
    }

    [Fact]
    public void Situacao_SemAvaliadorEDepoisComAvaliador_PassaDeDisponivelAEmAnalise()
    {
        AvaliacaoDaConvocacao avaliacao = Avaliacao();
        avaliacao.Situacao.Should().Be(SituacaoDoCadastroNaBanca.Disponivel);

        avaliacao.Assumir(Designacao("avaliadora"), Instante);

        avaliacao.Situacao.Should().Be(SituacaoDoCadastroNaBanca.EmAnalise);
    }

    [Fact]
    public void Situacao_ComParecerEDepoisDevolvido_PassaDeConcluidaAEmAnalise()
    {
        CadastroConcluidoDeTeste cadastro = new();
        cadastro.Concluir();
        cadastro.Avaliacao.Situacao.Should().Be(SituacaoDoCadastroNaBanca.Concluida);
        Enum.GetValues<SituacaoDoCadastroNaBanca>().Where(situacao => AvaliacaoDaConvocacao.NaSituacao(situacao).Compile()(cadastro.Avaliacao))
            .Should().Equal(SituacaoDoCadastroNaBanca.Concluida);

        cadastro.Devolver();

        cadastro.Avaliacao.Situacao.Should().Be(SituacaoDoCadastroNaBanca.EmAnalise);
    }

    [Fact]
    public void SituacaoNaVotacao_SemAvaliador_FicaEmAnaliseENuncaDisponivel()
    {
        AvaliacaoDaConvocacao avaliacao = Avaliacao();

        avaliacao.SituacaoNaVotacao.Should().Be(SituacaoDoCadastroNaBanca.EmAnalise);
        SituacoesNaVotacao(avaliacao).Should().Equal(SituacaoDoCadastroNaBanca.EmAnalise);
    }

    [Fact]
    public void SituacaoNaVotacao_ComParecer_FicaConcluida()
    {
        CadastroConcluidoDeTeste cadastro = new();
        cadastro.Concluir();

        cadastro.Avaliacao.SituacaoNaVotacao.Should().Be(SituacaoDoCadastroNaBanca.Concluida);
        SituacoesNaVotacao(cadastro.Avaliacao).Should().Equal(SituacaoDoCadastroNaBanca.Concluida);
    }

    private static IEnumerable<SituacaoDoCadastroNaBanca> SituacoesNaVotacao(AvaliacaoDaConvocacao avaliacao) =>
        Enum.GetValues<SituacaoDoCadastroNaBanca>().Where(situacao => AvaliacaoDaConvocacao.NaSituacaoDaVotacao(situacao).Compile()(avaliacao));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NaSituacao_CadaSituacao_SelecionaSoAsAvaliacoesQueEstaoNela(bool comAvaliador)
    {
        AvaliacaoDaConvocacao avaliacao = Avaliacao();
        if (comAvaliador) avaliacao.Assumir(Designacao("avaliadora"), Instante);

        Enum.GetValues<SituacaoDoCadastroNaBanca>().Where(situacao => AvaliacaoDaConvocacao.NaSituacao(situacao).Compile()(avaliacao))
            .Should().Equal(avaliacao.Situacao);
    }

    [Fact]
    public void Assumir_CadastroSemAvaliador_PassaAQuemAssume()
    {
        AvaliacaoDaConvocacao avaliacao = Avaliacao();
        DesignacaoNaBanca designacao = Designacao("avaliadora");

        AtribuicaoDaAvaliacao atribuicao = avaliacao.Assumir(designacao, Instante).Value!;

        avaliacao.DesignacaoId.Should().Be(designacao.Id);
        avaliacao.AtribuicaoVigenteId.Should().Be(atribuicao.Id);
    }

    [Fact]
    public void Assumir_CadastroSemAvaliador_RegistraAPrimeiraAtribuicao()
    {
        AvaliacaoDaConvocacao avaliacao = Avaliacao();
        DesignacaoNaBanca designacao = Designacao("avaliadora");

        AtribuicaoDaAvaliacao atribuicao = avaliacao.Assumir(designacao, Instante).Value!;

        atribuicao.Id.Version.Should().Be(7);
        atribuicao.Should().BeEquivalentTo(new { AvaliacaoId = avaliacao.Id, DesignacaoId = designacao.Id, AtribuidaEm = Instante });
        atribuicao.Should().BeEquivalentTo(new { AtribuidaPorEmissor = "emissor-de-teste", AtribuidaPorContaId = "avaliadora" });
        atribuicao.AtribuicaoAnteriorId.Should().BeNull();
        atribuicao.Justificativa.Should().BeNull();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Assumir_CadastroComAvaliador_RecusaEConservaQuemJaAvalia(bool mesmaPessoa)
    {
        AvaliacaoDaConvocacao avaliacao = Avaliacao();
        DesignacaoNaBanca primeira = Designacao("avaliadora");
        AtribuicaoDaAvaliacao atribuicao = avaliacao.Assumir(primeira, Instante).Value!;

        Result<AtribuicaoDaAvaliacao> recusa = avaliacao.Assumir(mesmaPessoa ? primeira : Designacao("outra"), Instante.AddMinutes(1));

        recusa.Error!.Code.Should().Be(AvaliacaoDaConvocacaoErrorCodes.JaAtribuida);
        avaliacao.DesignacaoId.Should().Be(primeira.Id);
        avaliacao.AtribuicaoVigenteId.Should().Be(atribuicao.Id);
    }

    [Fact]
    public void RecusaParaAssumir_CadastroSemAvaliador_NaoRecusaNemAltera()
    {
        AvaliacaoDaConvocacao avaliacao = Avaliacao();

        avaliacao.RecusaParaAssumir().Should().BeNull();

        avaliacao.DesignacaoId.Should().BeNull();
    }

    [Fact]
    public void RecusaParaAssumir_CadastroComAvaliador_OrientaAAtualizarALista()
    {
        AvaliacaoDaConvocacao avaliacao = Avaliacao();
        avaliacao.Assumir(Designacao("avaliadora"), Instante);

        avaliacao.RecusaParaAssumir().Should().Be(new DomainError(AvaliacaoDaConvocacaoErrorCodes.JaAtribuida,
            "Este cadastro já está com uma pessoa avaliadora. Atualize a lista."));
    }

    [Fact]
    public void Assumir_InstanteEmOutroFuso_GuardaEmUtcComAPrecisaoDoBanco()
    {
        DateTimeOffset local = new DateTimeOffset(2027, 2, 2, 9, 0, 0, TimeSpan.FromHours(-3)).AddTicks(7);

        AtribuicaoDaAvaliacao atribuicao = Avaliacao().Assumir(Designacao("avaliadora"), local).Value!;

        atribuicao.AtribuidaEm.Should().BeExactly(Instante);
    }

    [Fact]
    public void Assumir_SemInstante_Recusa() =>
        FluentActions.Invoking(() => Avaliacao().Assumir(Designacao("avaliadora"), default))
            .Should().Throw<ArgumentOutOfRangeException>().WithParameterName("instante");

    [Fact]
    public void Atribuir_CadastroSemAvaliador_RegistraQuemAtribuiuEAJustificativa()
    {
        AvaliacaoDaConvocacao avaliacao = Avaliacao();
        DesignacaoNaBanca destino = Designacao("avaliadora");

        AtribuicaoDaAvaliacao atribuicao = avaliacao.Atribuir(destino, Presidencia, Justificativa, Instante).Value!;

        avaliacao.Should().BeEquivalentTo(new { DesignacaoId = destino.Id, AtribuicaoVigenteId = atribuicao.Id });
        atribuicao.Should().BeEquivalentTo(new { AvaliacaoId = avaliacao.Id, DesignacaoId = destino.Id, AtribuidaEm = Instante });
        atribuicao.Should().BeEquivalentTo(new { AtribuidaPorEmissor = "emissor-da-presidencia", AtribuidaPorContaId = "presidencia" });
        atribuicao.AtribuicaoAnteriorId.Should().BeNull();
        atribuicao.Justificativa.Should().BeSameAs(Justificativa);
    }

    [Fact]
    public void Atribuir_CadastroDeOutraPessoa_SucedeAAtribuicaoAnterior()
    {
        AvaliacaoDaConvocacao avaliacao = Avaliacao();
        Guid anterior = avaliacao.Assumir(Designacao("primeira"), Instante).Value!.Id;
        DesignacaoNaBanca destino = Designacao("segunda");

        AtribuicaoDaAvaliacao atribuicao = avaliacao.Atribuir(destino, Presidencia, Justificativa, Instante.AddMinutes(1)).Value!;

        atribuicao.AtribuicaoAnteriorId.Should().Be(anterior);
        avaliacao.Should().BeEquivalentTo(new { DesignacaoId = destino.Id, AtribuicaoVigenteId = atribuicao.Id });
    }

    [Fact]
    public void Atribuir_AQuemJaTemOCadastro_RecusaEConservaAAtribuicao()
    {
        AvaliacaoDaConvocacao avaliacao = Avaliacao();
        DesignacaoNaBanca destino = Designacao("avaliadora");
        Guid vigente = avaliacao.Assumir(destino, Instante).Value!.Id;

        Result<AtribuicaoDaAvaliacao> recusa = avaliacao.Atribuir(destino, Presidencia, Justificativa, Instante);

        recusa.Error.Should().Be(new DomainError(AvaliacaoDaConvocacaoErrorCodes.JaAtribuida, "Este cadastro já está com a pessoa escolhida."));
        avaliacao.AtribuicaoVigenteId.Should().Be(vigente);
    }
}
