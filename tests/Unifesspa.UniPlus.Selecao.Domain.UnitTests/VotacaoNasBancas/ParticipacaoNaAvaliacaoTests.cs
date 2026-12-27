namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.VotacaoNasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;

using static AvaliacaoEmVotacaoDeTeste;

using Codigos = Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao.VotacaoDaBancaErrorCodes;

public sealed class ParticipacaoNaAvaliacaoTests
{
    private readonly AvaliacaoEmVotacaoDeTeste _teste = new();

    [Fact]
    public void ParticipacaoDe_AntesEDepoisDoEncerramento_DizOQueAPessoaFezEPodeFazer()
    {
        ParticipacaoNaAvaliacao antes = _teste.Votacoes.ParticipacaoDe(_teste.Atuacao(_teste.Integrante), []);
        ParticipacaoNaAvaliacao semLugar = _teste.Votacoes.ParticipacaoDe(_teste.Atuacao(_teste.Suplente), []);
        _teste.Votar(_teste.Presidencia);
        _teste.Votar(_teste.Vice);
        _teste.Votar(_teste.Integrante);

        ParticipacaoNaAvaliacao depois = _teste.Votacoes.ParticipacaoDe(_teste.Atuacao(_teste.Integrante), []);

        (antes.MeuVoto, antes.PodeVotar, antes.PodeEncerrar).Should().Be((null, true, false));
        CodigosDe(antes.ImpedimentosDoEncerramento).Should().Equal(Codigos.FaltamVotos);
        CodigosDe(semLugar.ImpedimentosDoVoto).Should().Equal(Codigos.SemLugar);
        depois.MeuVoto!.Sentido.Should().Be(SentidoDoMotivo.Favoravel);
        CodigosDe(depois.ImpedimentosDoVoto).Should().Equal(Codigos.NumeroEncerrado);
        CodigosDe(depois.ImpedimentosDoEncerramento).Should().Equal(Codigos.NumeroEncerrado);
    }

    [Fact]
    public void ParticipacaoDe_ComAVotacaoAberta_SoImpedeOParecerAteOEncerramento()
    {
        ParticipacaoNaAvaliacao antes = _teste.Votacoes.ParticipacaoDe(_teste.Atuacao(_teste.Presidencia), []);

        ParticipacaoNaAvaliacao depois =
            _teste.Decidida().Votacoes.ParticipacaoDe(_teste.Atuacao(_teste.Presidencia), []);

        CodigosDe(antes.ImpedimentosDoParecer).Should().Equal(Codigos.EmCurso);
        (antes.PodeRegistrarParecer, depois.PodeRegistrarParecer).Should().Be((false, true));
    }

    [Theory]
    [InlineData("FAVORAVEL")]
    [InlineData("DESFAVORAVEL")]
    public void ParticipacaoDe_DoisVotosSemAPresidencia_DizQueOEncerramentoEsperaOVotoDela(string doIntegrante)
    {
        AvaliacaoEmVotacaoDeTeste teste = new(QuorumDois);
        teste.Votar(teste.Vice);
        teste.Votar(teste.Integrante, Informado(doIntegrante));

        ParticipacaoNaAvaliacao participacao = teste.Votacoes.ParticipacaoDe(teste.Atuacao(teste.Presidencia), []);

        (participacao.PodeVotar, participacao.PodeEncerrar, participacao.PodeRegistrarParecer).Should().Be((true, false, false));
        CodigosDe(participacao.ImpedimentosDoEncerramento).Should().Equal(Codigos.VotosInsuficientesParaEncerrar);
        CodigosDe(participacao.ImpedimentosDoParecer).Should().Equal(Codigos.EmCurso);
    }

    [Fact]
    public void ParticipacaoDe_ComRecusaDaSituacao_ImpedeOVotoEOEncerramento()
    {
        FieldError publicado = new(null, AvaliacaoDaConvocacaoErrors.ResultadoPublicado());

        ParticipacaoNaAvaliacao participacao =
            _teste.Votacoes.ParticipacaoDe(_teste.Atuacao(_teste.Integrante), [publicado]);

        CodigosDe(participacao.ImpedimentosDoVoto).Should().Equal(publicado.Error.Code);
        CodigosDe(participacao.ImpedimentosDoEncerramento).Should().Equal(publicado.Error.Code, Codigos.FaltamVotos);
        CodigosDe(participacao.ImpedimentosDoParecer).Should().Equal(publicado.Error.Code, Codigos.EmCurso);
        participacao.ToString().Should().Be(nameof(ParticipacaoNaAvaliacao));
    }
}
