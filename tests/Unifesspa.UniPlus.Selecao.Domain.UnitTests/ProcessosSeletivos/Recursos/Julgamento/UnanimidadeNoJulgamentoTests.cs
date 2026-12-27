namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos.Julgamento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas.Votacao;

using Xunit;

/// <summary>
/// Na banca que decide por unanimidade, o julgamento do recurso conta os votos como nas demais votações: todos no mesmo sentido
/// decidem; divididos, vale o que o edital declara para quando não há unanimidade, sem voto de desempate.
/// </summary>
public sealed class UnanimidadeNoJulgamentoTests
{
    [Theory(DisplayName = "Com todos os votos no mesmo sentido, o julgamento apura esse sentido")]
    [InlineData(SentidoDoMotivo.Favoravel, ResultadoSemUnanimidade.Desfavoravel)]
    [InlineData(SentidoDoMotivo.Desfavoravel, ResultadoSemUnanimidade.Favoravel)]
    public void TodosNoMesmoSentido_Decidem(SentidoDoMotivo voto, ResultadoSemUnanimidade semUnanimidade)
    {
        JulgamentoDeTeste teste = Votado(semUnanimidade, presidencia: voto, integrante: voto);

        VotacaoDoJulgamento votacao = teste.Encerrar(teste.Presidencia).Value!;

        votacao.SentidoApurado.Should().Be(voto);
    }

    [Theory(DisplayName = "Com os votos divididos, vale o resultado declarado para a falta de unanimidade, mesmo contra o voto da presidência")]
    [InlineData(ResultadoSemUnanimidade.Favoravel, SentidoDoMotivo.Desfavoravel, SentidoDoMotivo.Favoravel)]
    [InlineData(ResultadoSemUnanimidade.Desfavoravel, SentidoDoMotivo.Favoravel, SentidoDoMotivo.Desfavoravel)]
    public void VotosDivididos_ValeOQueOEditalDeclara(
        ResultadoSemUnanimidade semUnanimidade, SentidoDoMotivo daPresidencia, SentidoDoMotivo doIntegrante)
    {
        JulgamentoDeTeste teste = Votado(semUnanimidade, daPresidencia, doIntegrante);

        VotacaoDoJulgamento votacao = teste.Encerrar(teste.Presidencia).Value!;

        votacao.SentidoApurado.Should().Be(doIntegrante);
        (votacao.Favoraveis, votacao.Desfavoraveis).Should().Be((1, 1));
    }

    [Fact(DisplayName = "Com os votos divididos e nova votação declarada, a votação não se encerra")]
    public void VotosDivididos_ComNovaVotacao_NaoEncerra()
    {
        JulgamentoDeTeste teste = Votado(ResultadoSemUnanimidade.NovaVotacao, SentidoDoMotivo.Favoravel, SentidoDoMotivo.Desfavoravel);

        Result<VotacaoDoJulgamento> encerramento = teste.Encerrar(teste.Presidencia);

        encerramento.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(JulgamentoDeRecursoErrorCodes.VotacaoSemMaioria);
        teste.Julgamento.PropostaAtual!.Votacao.Should().BeNull();
    }

    private static JulgamentoDeTeste Votado(
        ResultadoSemUnanimidade semUnanimidade, SentidoDoMotivo presidencia, SentidoDoMotivo integrante)
    {
        JulgamentoDeTeste teste = new(RegrasEVotosDeTeste.PorUnanimidade(3, 2, semUnanimidade));
        teste.Propor();
        teste.Votar(teste.Presidencia, presidencia).IsSuccess.Should().BeTrue();
        teste.Votar(teste.Integrante, integrante).IsSuccess.Should().BeTrue();
        return teste;
    }
}
