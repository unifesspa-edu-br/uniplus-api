namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos.Julgamento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;

/// <summary>
/// Para a banca com que o julgamento não está, ele não existe: a recusa vem sozinha, mesmo com o prazo em curso, a banca
/// incompleta e o pedido sem os dados.
/// </summary>
public sealed class JulgamentoComOutraBancaTests
{
    private const int DentroDoPrazo = 0;
    private readonly JulgamentoDeTeste _teste = new();
    private readonly BancaDeTeste _outra = new();
    private readonly AtuacaoNoJulgamento _daOutra;
    private readonly Guid _proposta;

    public JulgamentoComOutraBancaTests()
    {
        _outra.Titular("presidencia", FuncaoNaBanca.Presidencia);
        _proposta = _teste.Propor().Id;
        AtuacaoNoJulgamento daBanca = _teste.Atuacao(_teste.Presidencia, DentroDoPrazo);
        _daOutra = daBanca with { NaVotacao = daBanca.NaVotacao with { Lugares = _outra.LugaresNoDia(DentroDoPrazo) } };
    }

    [Fact(DisplayName = "Outra banca não registra proposta")]
    public void Propor() => ExigirSoNaoEncontrado(_teste.Julgamento.Propor(_daOutra));

    [Fact(DisplayName = "Outra banca não vota")]
    public void Votar() => ExigirSoNaoEncontrado(_teste.Julgamento.Votar(_daOutra, _proposta, sentido: null));

    [Fact(DisplayName = "Outra banca não encerra a votação")]
    public void Encerrar() => ExigirSoNaoEncontrado(_teste.Julgamento.Encerrar(_daOutra, _proposta));

    [Fact(DisplayName = "Outra banca não devolve a proposta")]
    public void Devolver() =>
        ExigirSoNaoEncontrado(_teste.Julgamento.Devolver(_daOutra, _proposta, justificativa: null, JulgamentoDeTeste.JustificativaCifrada));

    [Fact(DisplayName = "Outra banca não decide")]
    public void Decidir() =>
        ExigirSoNaoEncontrado(_teste.Julgamento.Decidir(_daOutra, _teste.Pedido(motivo: null, justificativa: null), new([], false), JulgamentoDeTeste.JustificativaCifrada));

    [Fact(DisplayName = "Encaminhado o julgamento a outra banca, a anterior já não vota nele")]
    public void Votar_DepoisDeEncaminhadoAOutraBanca()
    {
        _teste.Votar(_teste.Integrante, SentidoDoMotivo.Favoravel).IsSuccess.Should().BeTrue();
        _teste.Julgamento.Encaminhar(_outra.Id, Guid.CreateVersion7(), BancaDeTeste.Dia(2)).IsSuccess.Should().BeTrue();

        ExigirSoNaoEncontrado(_teste.Votar(_teste.Presidencia, SentidoDoMotivo.Favoravel, propostaId: _proposta));

        _teste.Julgamento.Propostas.Should().ContainSingle().Which.Votos.Should().ContainSingle();
    }

    private static void ExigirSoNaoEncontrado<T>(Result<T> resultado)
    {
        FieldError recusa = resultado.Errors.Should().ContainSingle().Subject;
        (recusa.Field, recusa.Error.Code).Should().Be((null, JulgamentoDeRecursoErrorCodes.JulgamentoNaoEncontrado));
    }
}
