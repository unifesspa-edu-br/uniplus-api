namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.VotacaoNasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

using static AvaliacaoEmVotacaoDeTeste;
using static ComposicaoDasBancas.BancaDeTeste;

/// <summary>
/// A votação encerrada guarda quem integrou a banca em qualquer momento do primeiro voto ao encerramento, com o período, mesmo
/// sem ter votado.
/// </summary>
public sealed class IntegrantesDaVotacaoTests
{
    private readonly AvaliacaoEmVotacaoDeTeste _teste = new();

    private static IEnumerable<(Guid LugarId, Guid DesignacaoId, DateTimeOffset De, DateTimeOffset Ate, bool Votou)> Ocupacao(
        VotacaoDaAvaliacao votacao) => votacao.Integrantes.Select(integrante =>
            (integrante.LugarId, integrante.DesignacaoId, integrante.IntegrouDe, integrante.IntegrouAte, integrante.Votou));

    private static (Guid, Guid, DateTimeOffset, DateTimeOffset, bool) Linha(
        DesignacaoNaBanca lugar, DesignacaoNaBanca quem, (int De, int Ate) dias, bool votou) =>
        (lugar.Id, quem.Id, Dia(dias.De), Dia(dias.Ate), votou);

    private static DesignacaoNaBanca Trocar(AvaliacaoEmVotacaoDeTeste teste, DesignacaoNaBanca saindo, string conta, int dia)
    {
        teste.Banca.Revogar(saindo, dia);
        return teste.Banca.Titular(conta, designadaNoDia: dia);
    }

    private static void VotarNoDia(AvaliacaoEmVotacaoDeTeste teste, int dia, params DesignacaoNaBanca[] quem) =>
        Array.ForEach(quem, pessoa => teste.Votar(pessoa, dia: dia).IsSuccess.Should().BeTrue());

    private static void EmpatarNoDia1(AvaliacaoEmVotacaoDeTeste teste)
    {
        teste.Votar(teste.Presidencia, dia: 1);
        teste.Votar(teste.Vice, dia: 1);
        teste.Votar(teste.Integrante, Informado("DESFAVORAVEL"), dia: 1);
        teste.Votar(teste.OutrosIntegrantes[0], Informado("DESFAVORAVEL"), dia: 1)
            .Value!.Encerrada!.AbreNovaVotacao.Should().BeTrue();
    }

    [Fact]
    public void Encerrar_TitularTrocadoSemVotar_GuardaOsDoisNoMesmoLugarComOsPeriodos()
    {
        AvaliacaoEmVotacaoDeTeste teste = new(QuorumDois);
        teste.Votar(teste.Presidencia, dia: 1);
        DesignacaoNaBanca nova = Trocar(teste, teste.Integrante, "nova", 2);
        teste.Votar(teste.Vice, dia: 3);

        VotacaoDaAvaliacao encerrada = teste.Encerrar(teste.Presidencia, dia: 3).Value!;

        Ocupacao(encerrada).Should().BeEquivalentTo(
        [
            Linha(teste.Presidencia, teste.Presidencia, (1, 3), true), Linha(teste.Vice, teste.Vice, (1, 3), true),
            Linha(teste.Integrante, teste.Integrante, (1, 2), false), Linha(teste.Integrante, nova, (2, 3), false),
        ]);
        encerrada.Integrantes.Should().OnlyContain(integrante => integrante.VotacaoId == encerrada.Id);
    }

    [Fact]
    public void Encerrar_TitularQueSaiuAntesDoPrimeiroVoto_FicaForaDaVotacao()
    {
        DesignacaoNaBanca nova = Trocar(_teste, _teste.Integrante, "nova", 1);
        _teste.Votar(_teste.Presidencia);
        _teste.Votar(_teste.Vice);

        VotacaoDaAvaliacao encerrada = _teste.Votar(nova).Value!.Encerrada!;

        encerrada.Integrantes.Select(static integrante => integrante.DesignacaoId)
            .Should().BeEquivalentTo([_teste.Presidencia.Id, _teste.Vice.Id, nova.Id]);
    }

    [Fact]
    public void Encerrar_ComSubstituicoes_GuardaSubstituidosESuplenteEOViceUmaVez()
    {
        AvaliacaoEmVotacaoDeTeste teste = new(QuorumDois);
        teste.Banca.Substituir(teste.Presidencia, teste.Vice, 1, 5);
        teste.Banca.Substituir(teste.Integrante, teste.Suplente, 1, 5);
        teste.Votar(teste.Vice);
        teste.Votar(teste.Suplente);

        VotacaoDaAvaliacao encerrada = teste.Encerrar(teste.Vice, dia: 3).Value!;

        Ocupacao(encerrada).Should().BeEquivalentTo(
        [
            Linha(teste.Vice, teste.Vice, (2, 3), true), Linha(teste.Integrante, teste.Suplente, (2, 3), true),
            Linha(teste.Presidencia, teste.Presidencia, (2, 3), false), Linha(teste.Integrante, teste.Integrante, (2, 3), false),
        ]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Encerrar_SuplenteCompletandoABanca_OcupaOLugarDaPresidenciaVoteOuNao(bool suplenteVota)
    {
        AvaliacaoEmVotacaoDeTeste teste = new(QuorumDois);
        teste.Banca.Substituir(teste.Presidencia, teste.Vice, 1, 5);
        teste.Banca.Substituir(teste.Vice, teste.Suplente, 1, 5);
        teste.Votar(teste.Vice);
        teste.Votar(teste.Integrante);
        if (suplenteVota) { teste.Votar(teste.Suplente).IsSuccess.Should().BeTrue(); }

        VotacaoDaAvaliacao encerrada = teste.Encerrar(teste.Vice, dia: 3).Value!;

        Ocupacao(encerrada).Should().BeEquivalentTo(
        [
            Linha(teste.Vice, teste.Vice, (2, 3), true), Linha(teste.Integrante, teste.Integrante, (2, 3), true),
            Linha(teste.Presidencia, teste.Suplente, (2, 3), suplenteVota), Linha(teste.Presidencia, teste.Presidencia, (2, 3), false),
        ]);
    }

    [Fact]
    public void Encerrar_SuplenteDoViceQueSaiuQuandoOViceAssumiu_FicaNoLugarDoVice()
    {
        AvaliacaoEmVotacaoDeTeste teste = new(QuorumDois);
        teste.Banca.Substituir(teste.Vice, teste.Suplente, 1, 3);
        teste.Banca.Substituir(teste.Presidencia, teste.Vice, 3, 5);
        teste.Votar(teste.Integrante);
        teste.Votar(teste.Vice, dia: 4);

        VotacaoDaAvaliacao encerrada = teste.Encerrar(teste.Vice, dia: 4).Value!;

        Ocupacao(encerrada).Should().Contain(Linha(teste.Vice, teste.Suplente, (2, 3), false));
    }

    [Fact]
    public void Encerrar_SegundoSuplenteDoViceDepoisDaTrocaDeLugares_FicaNoLugarDoVice()
    {
        AvaliacaoEmVotacaoDeTeste teste = new(QuorumDois);
        DesignacaoNaBanca segundo = teste.Banca.Suplente("segundo-suplente");
        teste.Banca.Substituir(teste.Vice, teste.Suplente, 1, 3);
        teste.Votar(teste.Suplente);
        teste.Banca.Substituir(teste.Presidencia, teste.Vice, 3, 5);
        teste.Banca.Substituir(teste.Vice, segundo, 3, 5);
        teste.Votar(teste.Vice, dia: 4);

        VotacaoDaAvaliacao encerrada = teste.Encerrar(teste.Vice, dia: 4).Value!;

        Ocupacao(encerrada).Should().Contain(Linha(teste.Vice, segundo, (3, 4), false));
    }

    [Fact]
    public void Encerrar_SuplenteEmDuasSubstituicoes_GuardaDuasLinhasESoADoVotoComoVotada()
    {
        _teste.Banca.Substituir(_teste.Integrante, _teste.Suplente, 1, 2);
        _teste.Banca.Substituir(_teste.Integrante, _teste.Suplente, 3, 5);
        _teste.Votar(_teste.Presidencia, dia: 1);
        _teste.Votar(_teste.Suplente, dia: 4);

        VotacaoDaAvaliacao encerrada = _teste.Votar(_teste.Vice, dia: 4).Value!.Encerrada!;

        Ocupacao(encerrada).Where(linha => linha.DesignacaoId == _teste.Suplente.Id).Should().BeEquivalentTo(
        [
            Linha(_teste.Integrante, _teste.Suplente, (1, 2), false), Linha(_teste.Integrante, _teste.Suplente, (3, 4), true),
        ]);
    }

    [Fact]
    public void Encerrar_EntradaEVotoNoInstanteDoEncerramento_FicaNaVotacaoComoVotada()
    {
        _teste.Votar(_teste.Presidencia);
        _teste.Votar(_teste.Vice);
        DesignacaoNaBanca nova = Trocar(_teste, _teste.Integrante, "nova", 3);

        VotacaoDaAvaliacao encerrada = _teste.Votar(nova, dia: 3).Value!.Encerrada!;

        Ocupacao(encerrada).Should().Contain(Linha(_teste.Integrante, nova, (3, 3), true));
    }

    [Fact]
    public void Encerrar_SegundaVotacao_GuardaSoQuemIntegrouDesdeOPrimeiroVotoDela()
    {
        AvaliacaoEmVotacaoDeTeste teste = new(QuatroVotamComNovaVotacao);
        DesignacaoNaBanca quarta = teste.OutrosIntegrantes[0];
        EmpatarNoDia1(teste);
        DesignacaoNaBanca nova = Trocar(teste, teste.Integrante, "nova", 2);
        VotarNoDia(teste, 3, teste.Presidencia, teste.Vice, quarta);

        VotacaoDaAvaliacao segunda = teste.Votar(nova, dia: 4).Value!.Encerrada!;

        Ocupacao(segunda).Should().BeEquivalentTo(
        [
            Linha(teste.Presidencia, teste.Presidencia, (3, 4), true), Linha(teste.Vice, teste.Vice, (3, 4), true),
            Linha(quarta, quarta, (3, 4), true), Linha(teste.Integrante, nova, (3, 4), true),
        ]);
    }

    [Fact]
    public void Encerrar_ViceQueVotouPeloLugarDaPresidencia_TemUmaLinhaComOLugarDoVoto()
    {
        _teste.Banca.Substituir(_teste.Vice, _teste.Suplente, 1, 5);
        _teste.Votar(_teste.Suplente);
        _teste.Banca.Substituir(_teste.Presidencia, _teste.Vice, 3, 5);
        _teste.Votar(_teste.Vice, dia: 4).Value!.Voto.FuncaoDoVoto.Should().Be(FuncaoNaBanca.Presidencia);

        VotacaoDaAvaliacao encerrada = _teste.Votar(_teste.Integrante, dia: 4).Value!.Encerrada!;

        Ocupacao(encerrada).Should().BeEquivalentTo(
        [
            Linha(_teste.Presidencia, _teste.Vice, (2, 4), true), Linha(_teste.Vice, _teste.Suplente, (2, 4), true),
            Linha(_teste.Integrante, _teste.Integrante, (2, 4), true), Linha(_teste.Presidencia, _teste.Presidencia, (2, 4), false),
        ]);
    }
}
