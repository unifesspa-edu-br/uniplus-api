namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos.Julgamento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.Enums.SentidoDoMotivo;

/// <summary>A regra com desempate por nova votação conta como as outras e, sem maioria, não grava decisão.</summary>
public sealed class NovaVotacaoNaContagemDosVotosTests
{
    private static RegraDeDeliberacao Regra(int integrantes, CriterioDeVotacao criterio) => RegrasEVotosDeTeste.Criar(
        ModoDeDeliberacao.ColegiadaComVotacao, integrantes,
        new(2, criterio.Codigo(), DesempateDaVotacao.NovaVotacao.Codigo(), EncerramentoDaVotacao.PresidenciaNoQuorum.Codigo(), null));

    private static JulgamentoDeTeste ComViceNaPresidencia()
    {
        JulgamentoDeTeste teste = new(JulgamentoDeTeste.TodosVotamComNovaVotacao);
        teste.Propor();
        teste.Banca.Substituir(teste.Presidencia, teste.Vice, 1, 5);
        return teste;
    }

    [Fact]
    public void Apurar_ComMaioria_ApuraOSentido() =>
        RegrasEVotosDeTeste.Apurar(Regra(3, CriterioDeVotacao.MaioriaAbsoluta), "PF F D").Should().Be(new SentidoApurado(Favoravel));

    [Theory]
    [InlineData(3, CriterioDeVotacao.MaioriaSimples, "PF D")]
    [InlineData(5, CriterioDeVotacao.MaioriaAbsoluta, "PF F D")]
    public void Apurar_SemMaioria_ExigeNovaVotacaoMesmoComOVotoDaPresidencia(int integrantes, CriterioDeVotacao criterio, string votos) =>
        RegrasEVotosDeTeste.Apurar(Regra(integrantes, criterio), votos).Should().Be(new ExigeNovaVotacao());

    [Fact]
    public void Votar_TresVotosComDoisNoMesmoSentido_EncerraComADecisao()
    {
        JulgamentoDeTeste teste = new(JulgamentoDeTeste.TodosVotamComNovaVotacao);
        teste.Propor();
        teste.Votar(teste.Presidencia, Desfavoravel);
        teste.Votar(teste.Vice, Favoravel);
        teste.Votar(teste.Integrante, Favoravel);

        teste.Julgamento.PropostaAtual!.Votacao!.SentidoApurado.Should().Be(Favoravel);
    }

    [Fact]
    public void Encerrar_EmpateComOViceNaPresidencia_RecusaSemGravarDecisaoEConservaOsVotos()
    {
        JulgamentoDeTeste teste = ComViceNaPresidencia();
        teste.Votar(teste.Vice, Favoravel);
        teste.Votar(teste.Integrante, Desfavoravel);

        teste.Encerrar(teste.Vice).Errors.Select(erro => erro.Error.Code)
            .Should().Equal(JulgamentoDeRecursoErrorCodes.VotacaoSemMaioria);
        teste.Julgamento.PropostaAtual!.Votacao.Should().BeNull();
        teste.VotosQueContam.Should().HaveCount(2);
    }

    [Fact]
    public void Votar_MudandoOVotoDepoisDoEmpate_Decide()
    {
        JulgamentoDeTeste teste = ComViceNaPresidencia();
        teste.Votar(teste.Vice, Favoravel);
        teste.Votar(teste.Integrante, Desfavoravel);

        teste.Votar(teste.Integrante, Favoravel);

        teste.Julgamento.PropostaAtual!.Votacao!.SentidoApurado.Should().Be(Favoravel);
    }
}
