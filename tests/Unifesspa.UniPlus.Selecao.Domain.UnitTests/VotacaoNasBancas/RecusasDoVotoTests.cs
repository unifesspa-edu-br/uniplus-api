namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.VotacaoNasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;

using static AvaliacaoEmVotacaoDeTeste;

using Codigos = Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao.VotacaoDaBancaErrorCodes;

/// <summary>As recusas do voto saem juntas e na ordem, e cada uma só corta as que dependem dela.</summary>
public sealed class RecusasDoVotoTests
{
    private static readonly FieldError Publicado = new(null, AvaliacaoDaConvocacaoErrors.ResultadoPublicado());
    private static readonly FieldError SemEnvio = new(null, AvaliacaoDaConvocacaoErrors.SemEnvio());

    private static readonly VotoInformado TodoRecusado = Informado("TALVEZ", new string('a', 2001), "DUVIDA");

    private static readonly (string? Campo, string Codigo)[] DoConteudoEDaSituacao =
    [
        ("sentido", Codigos.SentidoInvalido),
        ("observacao", CodigosDeValidacao.Tamanho),
        ("marcacoes[1].resposta", ConferenciaDaBancaErrors.RespostaInvalida().Code),
        (null, Publicado.Error.Code),
        (null, SemEnvio.Error.Code),
    ];

    private readonly AvaliacaoEmVotacaoDeTeste _teste = new();

    private IEnumerable<(string?, string)> Recusas(DesignacaoNaBanca quem, int numero) => _teste.Votacoes
        .Votar(_teste.Atuacao(quem), Pedido(TodoRecusado, numero, Publicado, SemEnvio))
        .Errors.Select(static recusa => (recusa.Field, recusa.Error.Code));

    [Fact]
    public void Votar_NumeroQueNaoEstaValendo_NaoConfereOLugarEJuntaAsDemais() =>
        Recusas(_teste.Suplente, 2).Should().Equal([.. DoConteudoEDaSituacao, (null, Codigos.NumeroEncerrado)]);

    [Fact]
    public void Votar_SemLugar_JuntaOConteudoEASituacao() =>
        Recusas(_teste.Suplente, 1).Should().Equal([.. DoConteudoEDaSituacao, (null, Codigos.SemLugar)]);

    [Fact]
    public void Votar_LugarJaVotado_JuntaOConteudoEASituacao()
    {
        _teste.Votar(_teste.Integrante, dia: 0);
        _teste.Banca.Revogar(_teste.Integrante, 1);
        DesignacaoNaBanca nova = _teste.Banca.Titular("nova", designadaNoDia: 1);

        Recusas(nova, 1).Should().Equal([.. DoConteudoEDaSituacao, (null, Codigos.LugarJaVotou)]);
    }

    [Fact]
    public void Votar_RepetidoComRecusaDaSituacao_DizAsDuas()
    {
        _teste.Votar(_teste.Integrante);

        Result<VotoRegistrado> resultado =
            _teste.Votacoes.Votar(_teste.Atuacao(_teste.Integrante), Pedido(Informado(), daSituacao: Publicado));

        CodigosDe(resultado.Errors).Should().Equal(Publicado.Error.Code, Codigos.VotoRepetido);
    }

    [Fact]
    public void Votar_SemOVotoPreparadoPelaSituacao_DevolveSoAsRecusas()
    {
        PedidoDeVoto pedido = new(1, [], [SemEnvio], null);

        CodigosDe(_teste.Votacoes.Votar(_teste.Atuacao(_teste.Integrante), pedido).Errors).Should().Equal(SemEnvio.Error.Code);
    }
}
