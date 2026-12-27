namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos.Julgamento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;

using static Unifesspa.UniPlus.Selecao.Domain.Enums.SentidoDoMotivo;

/// <summary>Quando a votação se encerra, com qual sentido e quantos votos e ausências ficam registrados.</summary>
public sealed class EncerramentoDaVotacaoDoJulgamentoTests
{
    private static JulgamentoDeTeste ComProposta(bool todosVotam = false)
    {
        JulgamentoDeTeste teste = new(todosVotam ? JulgamentoDeTeste.TodosVotam : JulgamentoDeTeste.PresidenciaEncerra);
        teste.Propor();
        return teste;
    }

    private static void DeveRegistrar(VotacaoDoJulgamento? votacao, SentidoDoMotivo sentido, (int Favoraveis, int Desfavoraveis, int Ausentes) contagem)
    {
        votacao.Should().NotBeNull();
        votacao!.SentidoApurado.Should().Be(sentido);
        (votacao.Favoraveis, votacao.Desfavoraveis, votacao.Ausentes).Should().Be(contagem);
    }

    [Fact]
    public void Encerrar_DoisAZero_RegistraOSentidoAAusenciaEQuemEncerrou()
    {
        JulgamentoDeTeste teste = ComProposta();
        teste.Votar(teste.Presidencia, Favoravel);
        teste.Votar(teste.Integrante, Favoravel);

        VotacaoDoJulgamento votacao = teste.Encerrar(teste.Presidencia, dia: 3).Value!;

        DeveRegistrar(votacao, Favoravel, (2, 0, 1));
        votacao.EncerradaPorContaId.Should().Be("presidencia");
        votacao.EncerradaEm.Should().Be(BancaDeTeste.Dia(3));
        teste.Julgamento.PropostaAtual!.Votacao.Should().BeSameAs(votacao);
    }

    [Fact]
    public void Encerrar_DoisAUm_VenceAMaioriaMesmoContraAPresidencia()
    {
        JulgamentoDeTeste teste = ComProposta();
        teste.Votar(teste.Presidencia, Favoravel);
        teste.Votar(teste.Vice, Desfavoravel);
        teste.Votar(teste.Integrante, Desfavoravel);

        DeveRegistrar(teste.Encerrar(teste.Presidencia).Value, Desfavoravel, (1, 2, 0));
    }

    [Fact]
    public void Encerrar_UmAUmComVotoDaPresidencia_PrevaleceOVotoDela()
    {
        JulgamentoDeTeste teste = ComProposta();
        teste.Votar(teste.Presidencia, Desfavoravel);
        teste.Votar(teste.Integrante, Favoravel);

        DeveRegistrar(teste.Encerrar(teste.Presidencia).Value, Desfavoravel, (1, 1, 1));
    }

    [Fact]
    public void Encerrar_UmAUmSemVotoDaPresidencia_EsperaOVotoDela()
    {
        JulgamentoDeTeste teste = ComProposta();
        teste.Votar(teste.Vice, Favoravel);
        teste.Votar(teste.Integrante, Desfavoravel);

        teste.Encerrar(teste.Presidencia).Errors.Select(erro => erro.Error.Code).Should().Equal(VotacaoDaBancaErrorCodes.VotosInsuficientesParaEncerrar);
        teste.Julgamento.PropostaAtual!.Votacao.Should().BeNull();
    }

    [Fact]
    public void Encerrar_UmAUmComOViceNaPresidencia_PrevaleceOVotoDoVice()
    {
        JulgamentoDeTeste teste = ComProposta();
        teste.Banca.Substituir(teste.Presidencia, teste.Vice, 1, 5);
        teste.Votar(teste.Vice, Favoravel);
        teste.Votar(teste.Integrante, Desfavoravel);

        DeveRegistrar(teste.Encerrar(teste.Vice).Value, Favoravel, (1, 1, 1));
    }

    [Fact]
    public void Encerrar_PresidenciaVotouAntesDeSerSubstituida_OVotoDelaDesempata()
    {
        JulgamentoDeTeste teste = ComProposta();
        teste.Votar(teste.Presidencia, Desfavoravel);
        teste.Banca.Substituir(teste.Presidencia, teste.Vice, 3, 6);
        teste.Votar(teste.Vice, Favoravel, dia: 4);

        DeveRegistrar(teste.Encerrar(teste.Vice, dia: 4).Value, Desfavoravel, (1, 1, 1));
    }

    [Fact]
    public void Votar_TodosOsTitulares_EncerraSozinhaSoNoUltimoVoto()
    {
        JulgamentoDeTeste teste = ComProposta(todosVotam: true);
        teste.Votar(teste.Presidencia, Favoravel);
        teste.Votar(teste.Vice, Favoravel);
        teste.Julgamento.PropostaAtual!.Votacao.Should().BeNull();

        teste.Votar(teste.Integrante, Desfavoravel);

        DeveRegistrar(teste.Julgamento.PropostaAtual!.Votacao, Favoravel, (2, 1, 0));
        teste.Julgamento.PropostaAtual!.Votacao!.EncerradaPorContaId.Should().BeNull();
    }

    [Fact]
    public void Votar_TodosOsTitularesComOViceNaPresidencia_DoisVotosNaoDecidemEATitularQueVoltaDecide()
    {
        JulgamentoDeTeste teste = ComProposta(todosVotam: true);
        teste.Banca.Substituir(teste.Presidencia, teste.Vice, 1, 5);
        teste.Votar(teste.Integrante, Desfavoravel);
        teste.Votar(teste.Vice, Favoravel);
        teste.Julgamento.PropostaAtual!.Votacao.Should().BeNull();

        teste.Votar(teste.Presidencia, Desfavoravel, dia: 6);

        DeveRegistrar(teste.Julgamento.PropostaAtual!.Votacao, Desfavoravel, (1, 2, 0));
    }

    [Fact]
    public void Votar_TodosOsTitularesComVotoDaPresidenciaDepoisSubstituida_AindaEsperaOIntegrante()
    {
        JulgamentoDeTeste teste = ComProposta(todosVotam: true);
        teste.Votar(teste.Presidencia, Favoravel);
        teste.Banca.Substituir(teste.Presidencia, teste.Vice, 3, 6);
        teste.Votar(teste.Vice, Favoravel, dia: 4);

        teste.Encerrar(teste.Vice, dia: 4).Error!.Message.Should().Be("Falta 1 voto para encerrar a votação.");
        teste.Votar(teste.Integrante, Favoravel, dia: 4);

        DeveRegistrar(teste.Julgamento.PropostaAtual!.Votacao, Favoravel, (3, 0, 0));
    }

    [Fact]
    public void Encerrar_TodosOsTitularesComSubstituicaoDepoisDosVotos_EsperaOVotoQueFalta()
    {
        JulgamentoDeTeste teste = ComProposta(todosVotam: true);
        teste.Votar(teste.Vice, Favoravel);
        teste.Votar(teste.Integrante, Favoravel);
        teste.Banca.Substituir(teste.Presidencia, teste.Vice, 3, 6);

        teste.Encerrar(teste.Vice, dia: 4).Errors.Select(erro => erro.Error.Code).Should().Equal(VotacaoDaBancaErrorCodes.FaltamVotos);
        teste.Votar(teste.Presidencia, Favoravel, dia: 7);

        DeveRegistrar(teste.Julgamento.PropostaAtual!.Votacao, Favoravel, (3, 0, 0));
    }

    [Fact]
    public void Encerrar_ViceAntigoEViceNovoComVotoEmLugaresDiferentes_DesempataOQueExerceAPresidencia()
    {
        JulgamentoDeTeste teste = ComProposta();
        teste.Votar(teste.Vice, Desfavoravel);
        teste.Banca.Revogar(teste.Vice, 3);
        teste.Banca.Titular("novo-integrante", designadaNoDia: 4);
        teste.Banca.Revogar(teste.Integrante, 5);
        DesignacaoNaBanca novoVice = teste.Banca.Titular("novo-vice", FuncaoNaBanca.VicePresidencia, designadaNoDia: 6);
        teste.Banca.Substituir(teste.Presidencia, novoVice, 7, 9);
        teste.Votar(novoVice, Favoravel, dia: 8).Value!.LugarId.Should().Be(teste.Integrante.Id);

        DeveRegistrar(teste.Encerrar(novoVice, dia: 8).Value, Favoravel, (1, 1, 1));
    }

    [Fact]
    public void Encerrar_QuorumDeTodosComOViceNaPresidencia_RecusaPorFaltaDeQuorum()
    {
        JulgamentoDeTeste teste = new(JulgamentoDeTeste.PresidenciaEncerraComQuorumDeTres);
        teste.Propor();
        teste.Banca.Substituir(teste.Presidencia, teste.Vice, 1, 5);
        teste.Votar(teste.Vice, Favoravel);
        teste.Votar(teste.Integrante, Favoravel);

        teste.Encerrar(teste.Vice).Errors.Select(erro => erro.Error.Code).Should().Equal(VotacaoDaBancaErrorCodes.FaltamVotos);
    }

    [Fact]
    public void Encerrar_QuorumDeTresComUmAusente_EsperaOSuplenteENaoEncerraComDoisVotos()
    {
        JulgamentoDeTeste teste = new(JulgamentoDeTeste.QuorumDeTresComNovaVotacao);
        teste.Propor();
        teste.Votar(teste.Presidencia, Favoravel);
        teste.Votar(teste.Vice, Desfavoravel);

        teste.Encerrar(teste.Presidencia).Errors.Select(erro => erro.Error.Code).Should().Equal(VotacaoDaBancaErrorCodes.FaltamVotos);
        teste.Julgamento.PropostaAtual!.Votacao.Should().BeNull();

        teste.Banca.Substituir(teste.Integrante, teste.Suplente, 2, 9);
        teste.Votar(teste.Suplente, Favoravel, dia: 3).IsSuccess.Should().BeTrue();
        VotacaoDoJulgamento? votacao = teste.Encerrar(teste.Presidencia, dia: 3).Value;

        votacao!.SentidoApurado.Should().Be(Favoravel);
        (votacao.Favoraveis, votacao.Desfavoraveis).Should().Be((2, 1));
    }
}
