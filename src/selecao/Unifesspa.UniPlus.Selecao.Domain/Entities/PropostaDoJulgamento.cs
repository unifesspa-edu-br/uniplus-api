namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O resultado que se propõe para o recurso, com os votos dados a ele e o encerramento da votação.</summary>
public sealed class PropostaDoJulgamento : IForensicEntity
{
    private readonly List<VotoDoJulgamento> _votos = [];

    public Guid Id { get; private init; } = Guid.CreateVersion7();
    public Guid JulgamentoId { get; private init; }
    public Guid EncaminhamentoId { get; private init; }

    /// <summary>A posição entre as propostas do julgamento, a partir de 1.</summary>
    public int Numero { get; private init; }

    /// <summary>Se a proposta melhora o que a pessoa contestou.</summary>
    public bool ItemMelhora { get; private init; }

    public string RegistradaPor { get; private init; } = null!;
    public string? RegistradaPorNome { get; private init; }
    public DateTimeOffset RegistradaEm { get; private init; }

    /// <summary>Todos os registros de voto, inclusive os que já não contam.</summary>
    public IReadOnlyList<VotoDoJulgamento> Votos => _votos.AsReadOnly();

    /// <summary>O encerramento da votação; nulo enquanto ela está em curso.</summary>
    public VotacaoDoJulgamento? Votacao { get; private set; }

    /// <summary>A devolução da proposta; nula enquanto ela não é devolvida.</summary>
    public DevolucaoDaProposta? Devolucao { get; private set; }

    /// <summary>
    /// Se a votação foi favorável sem que a proposta melhore o que a pessoa contestou. Não há o que deferir, e resta devolver a
    /// proposta.
    /// </summary>
    public bool FavoravelSemMelhora => !ItemMelhora && Votacao is { SentidoApurado: SentidoDoMotivo.Favoravel };

    private PropostaDoJulgamento() { }

    public static PropostaDoJulgamento Criar(Guid julgamentoId, Guid encaminhamentoId, int numero, bool itemMelhora, AutoriaDoRegistro autoria)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(julgamentoId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(encaminhamentoId, Guid.Empty);
        ArgumentNullException.ThrowIfNull(autoria);
        return new()
        {
            JulgamentoId = julgamentoId,
            EncaminhamentoId = encaminhamentoId,
            Numero = numero,
            ItemMelhora = itemMelhora,
            RegistradaPor = autoria.RegistradoPor,
            RegistradaPorNome = autoria.RegistradoPorNome,
            RegistradaEm = JanelaDeTempo.EmUtc(autoria.RegistradoEm)!.Value,
        };
    }

    internal VotosDoJulgamento VotosRegistrados => new(Id, _votos);

    internal VotacaoDoJulgamento Encerrar(AtuacaoNoJulgamento atuacao, SentidoDoMotivo sentidoApurado, PessoaDaBanca? encerradaPor)
    {
        if (Votacao is not null) { throw new InvalidOperationException("A votação da proposta já foi encerrada."); }
        IReadOnlyList<VotoDoJulgamento> votos = VotosRegistrados.QueContam;
        int favoraveis = votos.Count(static voto => voto.Sentido == SentidoDoMotivo.Favoravel);
        Votacao = VotacaoDoJulgamento.Criar(Id, sentidoApurado, favoraveis, votos.Count - favoraveis,
            atuacao.Integrantes - votos.Count, encerradaPor, atuacao.Instante);
        return Votacao;
    }

    internal DevolucaoDaProposta Devolver(TextoSensivelCifrado justificativa, PessoaDaBanca devolvidaPor, DateTimeOffset instante)
    {
        if (Devolucao is not null) { throw new InvalidOperationException("A proposta já foi devolvida."); }
        Devolucao = DevolucaoDaProposta.Criar(Id, justificativa, devolvidaPor, instante);
        return Devolucao;
    }
}
