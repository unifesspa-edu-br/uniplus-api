namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.VotacaoNasBancas;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;

/// <summary>
/// Uma avaliação em votação por uma banca com presidência, vice-presidência, integrantes e um suplente, com dois itens de
/// conferência. Sem regra informada, três titulares votam e a votação se encerra sozinha; sem dia informado, os atos são do dia 2.
/// </summary>
internal sealed class AvaliacaoEmVotacaoDeTeste
{
    internal static readonly IReadOnlyList<string> Chaves = ["documento_legivel", "assinatura"];

    internal const string Observacao = "Documento conferido.";

    internal static readonly IReadOnlyList<Guid> Comprovantes = [Guid.CreateVersion7(), Guid.CreateVersion7()];

    /// <summary>Quórum 2, maioria simples, e a presidência encerra e desempata.</summary>
    internal static readonly RegraDeDeliberacao QuorumDois = RegrasEVotosDeTeste.Regra(3, 2, CriterioDeVotacao.MaioriaSimples);

    /// <summary>Quatro titulares votam e o empate manda votar de novo.</summary>
    internal static readonly RegraDeDeliberacao QuatroVotamComNovaVotacao = RegrasEVotosDeTeste.Criar(
        ModoDeDeliberacao.ColegiadaComVotacao, 4,
        new(4, CriterioDeVotacao.MaioriaSimples.Codigo(), DesempateDaVotacao.NovaVotacao.Codigo(),
            EncerramentoDaVotacao.TodosOsTitulares.Codigo(), null),
        temVicePresidente: true);

    private readonly RegraDeDeliberacao _regra;
    private readonly List<VotoDaAvaliacao> _votos = [];
    private readonly List<VotacaoDaAvaliacao> _encerradas = [];
    private readonly List<Guid> _devolvidas = [];

    internal AvaliacaoEmVotacaoDeTeste(RegraDeDeliberacao? regra = null, Guid? avaliacaoId = null)
    {
        Id = avaliacaoId ?? Guid.CreateVersion7();
        _regra = regra ?? RegrasEVotosDeTeste.TodosOsTitulares(3);
        Presidencia = Banca.Titular("presidencia", FuncaoNaBanca.Presidencia);
        Vice = Banca.Titular("vice", FuncaoNaBanca.VicePresidencia);
        Integrante = Banca.Titular("integrante");
        OutrosIntegrantes = [.. Enumerable.Range(4, _regra.Integrantes!.Value - 3).Select(numero => Banca.Titular($"integrante-{numero}"))];
        Suplente = Banca.Suplente("suplente");
    }

    internal Guid Id { get; }
    internal BancaDeTeste Banca { get; } = new();
    internal DesignacaoNaBanca Presidencia { get; }
    internal DesignacaoNaBanca Vice { get; }
    internal DesignacaoNaBanca Integrante { get; }
    internal IReadOnlyList<DesignacaoNaBanca> OutrosIntegrantes { get; }
    internal DesignacaoNaBanca Suplente { get; }

    internal IReadOnlyList<VotoDaAvaliacao> VotosVigentes() => [.. VotoVigente.Entre(
        _votos.AsQueryable(), _encerradas.Where(votacao => _devolvidas.Contains(votacao.Id)).AsQueryable())];

    /// <summary>A coleção como é montada do que já está gravado.</summary>
    internal VotacoesDaAvaliacao Votacoes => new(Id, _votos, _encerradas, _devolvidas);

    /// <summary>A coleção como a monta quem leu as devoluções antes de a última ser gravada.</summary>
    internal VotacoesDaAvaliacao LidasSemADevolucao => new(Id, _votos, _encerradas, []);

    /// <summary>A coleção como a monta quem leu os encerramentos antes de o último ser gravado.</summary>
    internal VotacoesDaAvaliacao LidasSemOEncerramento => new(Id, _votos, [], []);

    internal static VotoInformado Informado(
        string? sentido = "FAVORAVEL", string? observacao = Observacao, string assinatura = "ATENDIDO", IReadOnlyList<Guid>? lidos = null,
        Guid? escolha = null) =>
        new(sentido, observacao, [new("documento_legivel", "ATENDIDO"), new("assinatura", assinatura)], lidos ?? Comprovantes, escolha);

    internal static VotoPreparado Preparado(VotoEmClaro emClaro) =>
        new(emClaro, TextoSensivelCifrado.Reidratar([1]), ConteudoCifradoDasMarcacoes.Reidratar([2]));

    internal static PedidoDeVoto Pedido(VotoInformado informado, int numero = 1, params FieldError[] daSituacao)
    {
        IReadOnlyList<FieldError> doConteudo = informado.Recusas(Chaves);
        return new(numero, doConteudo, daSituacao, doConteudo.Count == 0 ? Preparado(informado.EmClaro(Chaves)) : null);
    }

    internal AtuacaoNaVotacao Atuacao(DesignacaoNaBanca quem, int dia = 2) =>
        new(quem.Pessoa, Banca.LugaresNoDia(dia), _regra, BancaDeTeste.Dia(dia));

    internal Result<VotoRegistrado> Votar(DesignacaoNaBanca quem, VotoInformado? informado = null, int dia = 2, int? numero = null) =>
        Gravar(Votacoes.Votar(Atuacao(quem, dia), Pedido(informado ?? Informado(), numero ?? Votacoes.NumeroAtual)));

    internal Result<VotacaoDaAvaliacao> Encerrar(
        DesignacaoNaBanca quem, int? numero = null, int dia = 2, params FieldError[] daSituacao)
    {
        Result<VotacaoDaAvaliacao> resultado =
            Votacoes.Encerrar(Atuacao(quem, dia), new(numero ?? Votacoes.NumeroAtual, daSituacao));
        if (resultado.IsSuccess)
        {
            _encerradas.Add(resultado.Value!);
        }

        return resultado;
    }

    /// <summary>Os três titulares votam igual, e a votação da regra padrão se encerra com esse sentido.</summary>
    internal AvaliacaoEmVotacaoDeTeste Decidida(string sentido = "FAVORAVEL")
    {
        Votar(Presidencia, Informado(sentido));
        Votar(Vice, Informado(sentido));
        Votar(Integrante, Informado(sentido));
        return this;
    }

    /// <summary>A decisão da última votação encerrada é devolvida, com parecer ou sem ele.</summary>
    internal AvaliacaoEmVotacaoDeTeste Devolvida()
    {
        _devolvidas.Add(Votacoes.Encerradas[^1].Id);
        return this;
    }

    internal static IEnumerable<string> CodigosDe(IEnumerable<FieldError> recusas) => recusas.Select(static recusa => recusa.Error.Code);

    private Result<VotoRegistrado> Gravar(Result<VotoRegistrado> resultado)
    {
        if (resultado.IsSuccess)
        {
            _votos.AddRange(resultado.Value!.Registros);
            if (resultado.Value.Encerrada is { } encerrada)
            {
                _encerradas.Add(encerrada);
            }
        }

        return resultado;
    }
}
