namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.NotaDaOferta;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos;

using static PessoasDeTeste;

public sealed class DireitoAoAcrescimoTests
{
    private static readonly ConfiguracaoDoFada Fator = AcrescimoDeTeste.Com(1.15m);

    [Fact(DisplayName = "Quem pede o Fator recebe o acréscimo que o processo declara")]
    public void De_Verdadeiro_DaOAcrescimo() =>
        DireitoAoAcrescimo.De(Fator, Pessoa(Leandro).PedindoOFator().Dados).Should().BeSameAs(Fator);

    [Fact(DisplayName = "Não pedir, não responder, não se aplicar ou ainda não ser conhecido não dá o acréscimo")]
    public void De_SemOValorVerdadeiro_NaoDaOAcrescimo()
    {
        DadoResolvido[] semDireito =
            [CandidatosDeTeste.Valor(false), DadoResolvido.NaoInformado(), DadoResolvido.NaoAplicavel(), DadoResolvido.Indeterminado()];

        semDireito.Should().OnlyContain(static dado => DireitoAoAcrescimo.De(Fator, Pessoa(Leandro).Com(dado).Dados) == null);
    }

    [Fact(DisplayName = "O dado que a leitura não trouxe interrompe o cálculo, sem virar falta de direito")]
    public void De_DadoNaoLido_Lanca()
    {
        Action decidir = static () => DireitoAoAcrescimo.De(Fator, Pessoa(Leandro).Com(null).Dados);

        decidir.Should().Throw<InvalidOperationException>().WithMessage($"Inscrição {CandidatosDeTeste.Identidade(Leandro)}: *{DadoDoFator}*não foi lido.");
    }

    [Fact(DisplayName = "O dado que não é verdadeiro nem falso interrompe o cálculo, sem que a mensagem traga o valor")]
    public void De_DadoDeOutroTipo_LancaSemOValor()
    {
        Action decidir = static () => DireitoAoAcrescimo.De(Fator, Pessoa(Leandro).Com(CandidatosDeTeste.Valor("resposta da pessoa")).Dados);

        decidir.Should().Throw<InvalidOperationException>().WithMessage("*não é verdadeiro nem falso.")
            .Which.Message.Should().NotContain("resposta da pessoa");
    }

    [Fact(DisplayName = "Em processo sem Fator o dado nem é consultado")]
    public void De_ProcessoSemFator_NaoConsultaODado() =>
        DireitoAoAcrescimo.De(null, Pessoa(Leandro).Com(null).Dados).Should().BeNull();
}
