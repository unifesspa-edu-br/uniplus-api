namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.VotacaoNasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;

using static AvaliacaoEmVotacaoDeTeste;

using Codigos = Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao.VotacaoDaBancaErrorCodes;

public sealed class VotacoesDaAvaliacaoTests
{
    private readonly AvaliacaoEmVotacaoDeTeste _teste = new();

    [Fact]
    public void Votar_PrimeiroVoto_RegistraOLugarAAutoriaEOQueFoiLido()
    {
        VotoDaAvaliacao voto = _teste.Votar(_teste.Integrante).Value!.Voto;

        (voto.AvaliacaoId, voto.NumeroDaVotacao, voto.NumeroNaVotacao, voto.NumeroNoLugar).Should().Be((_teste.Id, 1, 1, 1));
        (voto.LugarId, voto.DesignacaoDeQuemVotouId, voto.FuncaoDoVoto)
            .Should().Be((_teste.Integrante.Id, _teste.Integrante.Id, FuncaoNaBanca.Integrante));
        (voto.RegistradoPorContaId, voto.RegistradoEm, voto.Sentido)
            .Should().Be(("integrante", BancaDeTeste.Dia(2), SentidoDoMotivo.Favoravel));
        voto.ComprovantesLidos.Should().Equal(Comprovantes.Order());
        voto.Id.Should().Be(voto.LerEmClaro().Conteudo.VotoId);
        _teste.Votacoes.VotoDe(_teste.Integrante.Pessoa).Should().BeSameAs(voto);
    }

    [Theory]
    [InlineData("DESFAVORAVEL", Observacao, "ATENDIDO")]
    [InlineData("FAVORAVEL", "outra observação", "ATENDIDO")]
    [InlineData("FAVORAVEL", Observacao, "NAO_ATENDIDO")]
    public void Votar_MudandoOQueOVotoDiz_AcrescentaOutroRegistroNoMesmoLugar(string sentido, string observacao, string assinatura)
    {
        _teste.Votar(_teste.Integrante);

        VotoDaAvaliacao novo = _teste.Votar(_teste.Integrante, Informado(sentido, observacao, assinatura)).Value!.Voto;

        (novo.NumeroNaVotacao, novo.NumeroNoLugar).Should().Be((2, 2));
        _teste.Votacoes.VotoDe(_teste.Integrante.Pessoa).Should().BeSameAs(novo);
    }

    [Fact]
    public void Votar_LendoOutrosComprovantes_NaoERepetido()
    {
        _teste.Votar(_teste.Integrante);

        _teste.Votar(_teste.Integrante, Informado(lidos: [.. Comprovantes, Guid.CreateVersion7()])).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Votar_IgualAoAnterior_ERecusadoMesmoComOsComprovantesEmOutraOrdem()
    {
        _teste.Votar(_teste.Integrante, Informado(observacao: "primeira"));

        VotoInformado igual = Informado(observacao: " primeira ", lidos: [Comprovantes[1], Comprovantes[0], Comprovantes[1]]);

        CodigosDe(_teste.Votar(_teste.Integrante, igual).Errors).Should().Equal(Codigos.VotoRepetido);
    }

    [Fact(DisplayName = "Votar igual depois de a unidade escolher outra lista de conferência não é repetir o voto")]
    public void Votar_IgualComOutraEscolhaDaLista_EAceito()
    {
        _teste.Votar(_teste.Integrante);

        _teste.Votar(_teste.Integrante, Informado(escolha: Guid.CreateVersion7())).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Votar_SuplenteSemSubstituirNinguem_NaoTemLugar() =>
        CodigosDe(_teste.Votar(_teste.Suplente).Errors).Should().Equal(Codigos.SemLugar);

    [Fact]
    public void Votar_SuplenteQueSubstitui_VotaPeloLugarDoTitular()
    {
        _teste.Banca.Substituir(_teste.Integrante, _teste.Suplente, 1, 5);

        VotoDaAvaliacao voto = _teste.Votar(_teste.Suplente).Value!.Voto;

        (voto.LugarId, voto.DesignacaoDeQuemVotouId).Should().Be((_teste.Integrante.Id, _teste.Suplente.Id));
    }

    [Fact]
    public void Votar_LugarComVotoDeOutraPessoa_ERecusado()
    {
        _teste.Votar(_teste.Integrante, dia: 0);
        _teste.Banca.Revogar(_teste.Integrante, 1);
        DesignacaoNaBanca nova = _teste.Banca.Titular("nova", designadaNoDia: 1);

        CodigosDe(_teste.Votar(nova).Errors).Should().Equal(Codigos.LugarJaVotou);
    }

    [Fact]
    public void Votar_DepoisDeMudarDeLugar_RegistraOLugarDeixadoEDepoisOVoto()
    {
        _teste.Votar(_teste.Integrante, dia: 0);
        _teste.Banca.Revogar(_teste.Vice, 1);
        _teste.Banca.Revogar(_teste.Integrante, 1);
        DesignacaoNaBanca comoVice = _teste.Banca.Titular("integrante", FuncaoNaBanca.VicePresidencia, designadaNoDia: 1);

        VotoRegistrado registrado = _teste.Votar(comoVice).Value!;

        registrado.Registros.Select(static voto => (voto.LugarId, voto.NumeroNaVotacao, voto.DeixouOLugar, voto.Sentido))
            .Should().Equal((_teste.Integrante.Id, 2, true, null), (_teste.Vice.Id, 3, false, SentidoDoMotivo.Favoravel));
        VotoDaAvaliacao deixado = registrado.Registros[0];
        (deixado.Conteudo, deixado.Marcacoes, deixado.ComprovantesLidos.Count).Should().Be((null, null, 0));
    }

    [Fact]
    public void RecusasParaVotar_ComLugarLivre_NaoHaRecusa() =>
        _teste.Votacoes.RecusasParaVotar(_teste.Atuacao(_teste.Presidencia), 1).Should().BeEmpty();

    [Fact]
    public void Votar_SemRecusaESemOVotoPreparado_Lanca() =>
        FluentActions.Invoking(() => _teste.Votacoes.Votar(_teste.Atuacao(_teste.Integrante), new PedidoDeVoto(1, [], [], null)))
            .Should().Throw<InvalidOperationException>();

    [Fact]
    public void NumeroAtual_SemVotos_EAPrimeira() => _teste.Votacoes.NumeroAtual.Should().Be(1);

    [Fact]
    public void Criar_ComVotoDeOutraAvaliacao_Recusa()
    {
        VotoDaAvaliacao voto = _teste.Votar(_teste.Integrante).Value!.Voto;

        FluentActions.Invoking(() => new VotacoesDaAvaliacao(Guid.CreateVersion7(), [voto], [], []))
            .Should().Throw<ArgumentException>().WithParameterName("votos");
    }

    [Fact]
    public void Criar_ComNumeroRepetidoNaVotacao_Recusa()
    {
        VotoDaAvaliacao voto = _teste.Votar(_teste.Integrante).Value!.Voto;

        FluentActions.Invoking(() => new VotacoesDaAvaliacao(_teste.Id, [voto, voto], [], []))
            .Should().Throw<ArgumentException>().WithParameterName("votos");
    }
}
