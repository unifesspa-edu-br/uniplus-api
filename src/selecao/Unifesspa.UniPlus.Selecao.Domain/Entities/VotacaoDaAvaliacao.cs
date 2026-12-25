namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;

/// <summary>
/// O encerramento de uma votação da avaliação, com o resultado e quem integrou a banca nela. Só existe depois de encerrada e não
/// se altera nem se exclui.
/// </summary>
public sealed class VotacaoDaAvaliacao : IForensicEntity
{
    private readonly List<IntegranteDaVotacao> _integrantes = [];
    private ConteudoDaVotacao? _emClaro;

    public Guid Id { get; private init; }
    public Guid AvaliacaoId { get; private init; }

    /// <summary>A posição entre as votações da avaliação, a partir de 1.</summary>
    public int Numero { get; private init; }

    /// <summary>O <see cref="ConteudoDaVotacao"/> cifrado; nulo até o repositório o cifrar, ao gravar.</summary>
    public TextoSensivelCifrado? ResultadoCifrado { get; private set; }

    /// <summary>Quem encerrou; nulo, como a conta, quando a votação se encerrou sozinha com o último voto.</summary>
    public string? EncerradaPorEmissor { get; private init; }

    public string? EncerradaPorContaId { get; private init; }
    public DateTimeOffset EncerradaEm { get; private init; }

    public IReadOnlyList<IntegranteDaVotacao> Integrantes => _integrantes.AsReadOnly();

    /// <summary>O resultado; nulo quando a votação terminou sem chegar a um sentido.</summary>
    /// <exception cref="InvalidOperationException">A votação foi lida do banco e o resultado não foi decifrado.</exception>
    public ResultadoDaVotacao? Resultado => LerEmClaro().Resultado;

    /// <summary>Se a votação terminou sem chegar a um sentido e a regra manda votar de novo.</summary>
    public bool AbreNovaVotacao => Resultado is null;

    /// <summary>O número da votação que este encerramento abre; nulo quando ele decidiu a avaliação.</summary>
    public int? NumeroDaSeguinte => AbreNovaVotacao ? Numero + 1 : null;

    private VotacaoDaAvaliacao() { }

    /// <param name="avaliacaoId">A avaliação votada.</param>
    /// <param name="numero">A posição entre as votações da avaliação.</param>
    /// <param name="resultado">O resultado; nulo quando a votação terminou sem chegar a um sentido.</param>
    /// <param name="integrantes">Quem ocupou lugar na banca durante a votação, e se votou.</param>
    /// <param name="encerradaPor">Quem encerrou; nulo quando o último voto encerrou a votação.</param>
    /// <param name="instante">O instante do encerramento.</param>
    public static VotacaoDaAvaliacao Criar(Guid avaliacaoId, int numero, ResultadoDaVotacao? resultado,
        IReadOnlyList<(LugarOcupado Lugar, bool Votou)> integrantes, PessoaDaBanca? encerradaPor, DateTimeOffset instante)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(avaliacaoId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfLessThan(numero, 1);
        ArgumentNullException.ThrowIfNull(integrantes);
        VotacaoDaAvaliacao votacao = Encerrada(avaliacaoId, numero, encerradaPor, instante);
        votacao._emClaro = new(votacao.Id, resultado);
        votacao._integrantes.AddRange(integrantes.Select(integrante => IntegranteDaVotacao.Criar(votacao.Id, integrante.Lugar, integrante.Votou)));
        return votacao;
    }

    /// <summary>O que o encerramento apurou.</summary>
    /// <exception cref="InvalidOperationException">A votação foi lida do banco e o resultado não foi decifrado.</exception>
    public ConteudoDaVotacao LerEmClaro() =>
        _emClaro ?? throw new InvalidOperationException($"O resultado da votação {Id} não foi decifrado.");

    /// <summary>Guarda o resultado cifrado; só o repositório, ao gravar, chama.</summary>
    internal void GuardarCifrado(TextoSensivelCifrado cifrado)
    {
        ArgumentNullException.ThrowIfNull(cifrado);
        ResultadoCifrado = cifrado;
    }

    /// <summary>Devolve o resultado decifrado; só o repositório, ao ler, chama.</summary>
    internal void Restaurar(ConteudoDaVotacao conteudo)
    {
        ArgumentNullException.ThrowIfNull(conteudo);
        if (conteudo.VotacaoId != Id)
        {
            throw new InvalidOperationException($"O conteúdo decifrado não é o da votação {Id}.");
        }

        _emClaro = conteudo;
    }

    private static VotacaoDaAvaliacao Encerrada(Guid avaliacaoId, int numero, PessoaDaBanca? encerradaPor, DateTimeOffset instante) => new()
    {
        Id = Guid.CreateVersion7(),
        AvaliacaoId = avaliacaoId,
        Numero = numero,
        EncerradaPorEmissor = encerradaPor?.Emissor,
        EncerradaPorContaId = encerradaPor?.ContaId,
        EncerradaEm = JanelaDeTempo.EmUtc(instante)!.Value,
    };
}
