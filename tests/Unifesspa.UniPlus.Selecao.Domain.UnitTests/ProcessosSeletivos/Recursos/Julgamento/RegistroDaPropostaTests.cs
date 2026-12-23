namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos.Julgamento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;

using Codigos = Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento.JulgamentoDeRecursoErrorCodes;

/// <summary>O registro da proposta: quem a assina, o prazo de recurso e as recusas que saem juntas (UNI-REQ-0429).</summary>
public sealed class RegistroDaPropostaTests
{
    private const int DentroDoPrazo = 0;
    private readonly JulgamentoDeTeste _teste = new();

    private static IEnumerable<string> CodigosDe<T>(Result<T> resultado) => resultado.Errors.Select(erro => erro.Error.Code);

    [Fact(DisplayName = "No instante em que o prazo de recurso termina, a proposta já se registra")]
    public void Propor_NoFimDoPrazo_Aceita() =>
        _teste.RegistrarProposta(JulgamentoDeTeste.FimDoPrazo).Value!.RegistradaEm.Should().Be(BancaDeTeste.Dia(JulgamentoDeTeste.FimDoPrazo));

    [Fact(DisplayName = "Com o prazo de recurso em curso, a proposta não se registra")]
    public void Propor_DentroDoPrazo_Recusa()
    {
        CodigosDe(_teste.RegistrarProposta(DentroDoPrazo)).Should().Equal(Codigos.PrazoEmCurso);

        _teste.Julgamento.Propostas.Should().BeEmpty();
    }

    [Fact(DisplayName = "A proposta fica em nome de quem atua, no instante do ato")]
    public void Propor_GuardaPessoaEInstante()
    {
        AtuacaoNoJulgamento atuacao = _teste.Atuacao(_teste.Presidencia, dia: 2) with { Pessoa = new("emissor", "presidencia", "Pessoa de Teste") };

        PropostaDoJulgamento proposta = _teste.Julgamento.Propor(atuacao, correcaoMelhora: false).Value!;

        (proposta.RegistradaPor, proposta.RegistradaPorNome, proposta.RegistradaEm)
            .Should().Be(("presidencia", "Pessoa de Teste", BancaDeTeste.Dia(2)));
    }

    [Fact(DisplayName = "A banca incompleta não impede registrar a proposta")]
    public void Propor_BancaIncompleta_Aceita()
    {
        _teste.Banca.Revogar(_teste.Vice, DentroDoPrazo);

        _teste.RegistrarProposta().IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "No julgamento decidido, o impedimento, o prazo, a decisão e a votação encerrada saem juntos")]
    public void Propor_TodasAsRecusasDepoisDaDecisao_SaemNaOrdem()
    {
        _teste.Concluir();

        CodigosDe(_teste.RegistrarProposta(DentroDoPrazo, impedida: true)).Should().Equal(
            Codigos.ImpedidoDeJulgar, Codigos.PrazoEmCurso, Codigos.JulgamentoConcluido, Codigos.VotacaoEncerrada);
        _teste.Julgamento.Propostas.Should().ContainSingle();
    }

    [Fact(DisplayName = "Sem encaminhamento, o impedimento e o prazo saem junto com a falta de banca")]
    public void Propor_TodasAsRecusasSemEncaminhamento_SaemNaOrdem() =>
        CodigosDe(JulgamentoDeTeste.Aberto().Propor(_teste.Atuacao(_teste.Presidencia, DentroDoPrazo, impedida: true), correcaoMelhora: false))
            .Should().Equal(Codigos.ImpedidoDeJulgar, Codigos.PrazoEmCurso, Codigos.SemEncaminhamento);
}
