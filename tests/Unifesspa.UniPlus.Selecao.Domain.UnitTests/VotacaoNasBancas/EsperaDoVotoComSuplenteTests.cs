namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.VotacaoNasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static AvaliacaoEmVotacaoDeTeste;

using Codigos = Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao.VotacaoDaBancaErrorCodes;

/// <summary>
/// O vice substitui a presidência do dia 3 ao 6, e o suplente substitui o vice do dia 3 ao 9, salvo quando o teste informa outro
/// fim. O suplente vota a favor no dia 4, pelo lugar da presidência; a titular volta, e os integrantes votam no dia 7.
/// </summary>
public sealed class EsperaDoVotoComSuplenteTests
{
    private const string AFavor = "FAVORAVEL";
    private const string Contra = "DESFAVORAVEL";

    [Theory]
    [InlineData(AFavor)]
    [InlineData(Contra)]
    public void ComATitularDeVolta_OEncerramentoEOsVotosDosDemaisSaoRecusados(string doIntegrante)
    {
        AvaliacaoEmVotacaoDeTeste teste = ComOsDoisVotos(QuorumDois, doIntegrante);

        CodigosDe(teste.Encerrar(teste.Presidencia, dia: 7).Errors).Should().Equal(Codigos.VotosInsuficientesParaEncerrar);
        CodigosDe(teste.Votar(teste.Presidencia, dia: 7).Errors).Should().Equal(Codigos.LugarJaVotou);
        CodigosDe(teste.Votar(teste.Suplente, dia: 7).Errors).Should().Equal(Codigos.SemLugar);
        CodigosDe(teste.Votar(teste.Vice, dia: 7).Errors).Should().Equal(Codigos.SemLugar);
    }

    [Theory]
    [InlineData(AFavor, SentidoDoMotivo.Favoravel)]
    [InlineData(Contra, SentidoDoMotivo.Desfavoravel)]
    public void DeVoltaOVice_OVotoDeleEncerraSemDesempate(string doIntegrante, SentidoDoMotivo sentido)
    {
        AvaliacaoEmVotacaoDeTeste teste = ComOsDoisVotos(QuorumDois, doIntegrante);

        teste.Votar(teste.Vice, Informado(Contra), dia: 10).IsSuccess.Should().BeTrue();

        VotacaoDaAvaliacao encerrada = teste.Encerrar(teste.Presidencia, dia: 10).Value!;
        (encerrada.Resultado!.Apuracao.Sentido, encerrada.Resultado.Forma).Should().Be((sentido, FormaDoResultado.Maioria));
    }

    [Fact]
    public void SubstituicaoDoViceTerminadaNoDia7_OVotoDeleNoDia8Encerra()
    {
        AvaliacaoEmVotacaoDeTeste teste = ComOsDoisVotos(QuorumDois, Contra, fimNoLugarDoVice: 7);
        CodigosDe(teste.Encerrar(teste.Presidencia, dia: 7).Errors).Should().Equal(Codigos.VotosInsuficientesParaEncerrar);

        teste.Votar(teste.Vice, dia: 8).IsSuccess.Should().BeTrue();

        teste.Encerrar(teste.Presidencia, dia: 8).Value!.Resultado!.Forma.Should().Be(FormaDoResultado.Maioria);
    }

    [Fact]
    public void OutroSuplenteNoLugarDoVice_OVotoDeleEncerra()
    {
        AvaliacaoEmVotacaoDeTeste teste = ComOsDoisVotos(QuorumDois, Contra, fimNoLugarDoVice: 7);
        DesignacaoNaBanca outro = teste.Banca.Suplente("suplente-2");
        teste.Banca.Substituir(teste.Vice, outro, 7, 9);

        teste.Votar(outro, dia: 8).IsSuccess.Should().BeTrue();

        teste.Encerrar(teste.Presidencia, dia: 8).Value!.Resultado!.Forma.Should().Be(FormaDoResultado.Maioria);
    }

    [Theory]
    [InlineData(CriterioDeVotacao.MaioriaSimples, AFavor)]
    [InlineData(CriterioDeVotacao.MaioriaSimples, Contra)]
    [InlineData(CriterioDeVotacao.MaioriaAbsoluta, AFavor)]
    [InlineData(CriterioDeVotacao.MaioriaAbsoluta, Contra)]
    public void BancaDeCinco_QuatroVotosSaoRecusadosEOQuintoEncerra(CriterioDeVotacao criterio, string dosOutrosDois)
    {
        AvaliacaoEmVotacaoDeTeste teste = ComOsDoisVotos(RegrasEVotosDeTeste.Regra(5, 3, criterio), AFavor);
        foreach (DesignacaoNaBanca outro in teste.OutrosIntegrantes)
        {
            teste.Votar(outro, Informado(dosOutrosDois), dia: 7).IsSuccess.Should().BeTrue();
        }

        CodigosDe(teste.Encerrar(teste.Presidencia, dia: 7).Errors).Should().Equal(Codigos.VotosInsuficientesParaEncerrar);
        teste.Votar(teste.Vice, Informado(Contra), dia: 10).IsSuccess.Should().BeTrue();

        teste.Encerrar(teste.Presidencia, dia: 10).Value!.Resultado!.Forma.Should().Be(FormaDoResultado.Maioria);
    }

    private static AvaliacaoEmVotacaoDeTeste ComOsDoisVotos(RegraDeDeliberacao regra, string doIntegrante, int fimNoLugarDoVice = 9)
    {
        AvaliacaoEmVotacaoDeTeste teste = new(regra);
        teste.Banca.Substituir(teste.Presidencia, teste.Vice, 3, 6);
        teste.Banca.Substituir(teste.Vice, teste.Suplente, 3, fimNoLugarDoVice);
        teste.Votar(teste.Suplente, dia: 4).IsSuccess.Should().BeTrue();
        teste.Votar(teste.Integrante, Informado(doIntegrante), dia: 7).IsSuccess.Should().BeTrue();
        return teste;
    }
}
