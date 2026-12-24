namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;

/// <summary>
/// Um registro de voto em um lugar da banca, em uma votação da avaliação. Só o último registro do lugar vale. Não se altera nem se
/// exclui: mudar o voto acrescenta outro registro.
/// </summary>
public sealed class VotoDaAvaliacao : IForensicEntity, IRegistroDeVoto
{
    private List<Guid> _comprovantesLidos = [];
    private VotoEmClaro? _emClaro;

    public Guid Id { get; private init; }
    public Guid AvaliacaoId { get; private init; }

    /// <summary>A votação da avaliação em que o voto foi dado, a partir de 1.</summary>
    public int NumeroDaVotacao { get; private init; }

    /// <summary>
    /// A posição entre os registros da mesma votação, a partir de 1. Ordena os registros do mesmo instante, que o relógio não
    /// distingue.
    /// </summary>
    public int NumeroNaVotacao { get; private init; }

    public Guid LugarId { get; private init; }

    /// <summary>A posição deste registro entre os do mesmo lugar na votação, a partir de 1.</summary>
    public int NumeroNoLugar { get; private init; }

    public Guid DesignacaoDeQuemVotouId { get; private init; }
    public FuncaoNaBanca FuncaoDoVoto { get; private init; }

    /// <summary>Os comprovantes dos envios que quem votou leu; nenhum no registro de quem deixou o lugar.</summary>
    public IReadOnlyList<Guid> ComprovantesLidos => _comprovantesLidos;

    /// <summary>O <see cref="ConteudoDoVoto"/> cifrado; nulo quando a pessoa deixou o lugar.</summary>
    public TextoSensivelCifrado? Conteudo { get; private init; }

    /// <summary>O <see cref="ConteudoDasMarcacoes"/> cifrado; nulo quando a pessoa deixou o lugar.</summary>
    public ConteudoCifradoDasMarcacoes? Marcacoes { get; private init; }

    /// <summary>Se a pessoa passou a votar por outro lugar e deixou este livre. O registro então não tem conteúdo.</summary>
    public bool DeixouOLugar => Conteudo is null;

    /// <summary>O sentido do voto; nulo quando a pessoa deixou o lugar.</summary>
    /// <exception cref="InvalidOperationException">O voto foi lido do banco e não foi decifrado.</exception>
    public SentidoDoMotivo? Sentido => DeixouOLugar ? null : LerEmClaro().Conteudo.Sentido;

    public string RegistradoPorEmissor { get; private init; } = null!;
    public string RegistradoPorContaId { get; private init; } = null!;
    public DateTimeOffset RegistradoEm { get; private init; }

    private VotoDaAvaliacao() { }

    /// <param name="avaliacaoId">A avaliação votada.</param>
    /// <param name="numeroDaVotacao">A votação em que o voto foi dado.</param>
    /// <param name="numeroNaVotacao">A posição do registro entre os da votação.</param>
    /// <param name="novo">O lugar, a pessoa e o instante do registro.</param>
    /// <param name="voto">O voto preparado; nulo no registro de quem deixou o lugar.</param>
    public static VotoDaAvaliacao Criar(
        Guid avaliacaoId, int numeroDaVotacao, int numeroNaVotacao, RegistroDeVotoNovo novo, VotoPreparado? voto)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(avaliacaoId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfLessThan(numeroDaVotacao, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(numeroNaVotacao, 1);
        ArgumentNullException.ThrowIfNull(novo);
        ConferirVoto(novo, voto);
        VotoDaAvaliacao registro = Assinado(avaliacaoId, numeroDaVotacao, numeroNaVotacao, novo, voto);
        registro._emClaro = voto?.EmClaro;
        registro._comprovantesLidos = [.. voto?.EmClaro.ComprovantesLidos ?? []];
        return registro;
    }

    /// <summary>O que o voto diz.</summary>
    /// <exception cref="InvalidOperationException">A pessoa deixou o lugar, ou o voto lido do banco não foi decifrado.</exception>
    public VotoEmClaro LerEmClaro() =>
        _emClaro ?? throw new InvalidOperationException($"O registro {Id} não tem voto decifrado.");

    /// <summary>Devolve o conteúdo decifrado; só o repositório, ao ler, chama.</summary>
    internal void Restaurar(ConteudoDoVoto conteudo, ConteudoDasMarcacoes marcacoes)
    {
        ArgumentNullException.ThrowIfNull(conteudo);
        ArgumentNullException.ThrowIfNull(marcacoes);
        if (DeixouOLugar || conteudo.VotoId != Id || marcacoes.RegistroId != Id)
        {
            throw new InvalidOperationException($"O conteúdo decifrado não é o do registro {Id}.");
        }

        _emClaro = new(conteudo, marcacoes, _comprovantesLidos);
    }

    private static VotoDaAvaliacao Assinado(
        Guid avaliacaoId, int numeroDaVotacao, int numeroNaVotacao, RegistroDeVotoNovo novo, VotoPreparado? voto) => new()
        {
            Id = voto?.EmClaro.Conteudo.VotoId ?? Guid.CreateVersion7(),
            AvaliacaoId = avaliacaoId,
            NumeroDaVotacao = numeroDaVotacao,
            NumeroNaVotacao = numeroNaVotacao,
            LugarId = novo.Lugar.LugarId,
            NumeroNoLugar = novo.NumeroNoLugar,
            DesignacaoDeQuemVotouId = novo.Lugar.DesignacaoDeQuemVotaId,
            FuncaoDoVoto = novo.Lugar.FuncaoDoVoto,
            Conteudo = voto?.ConteudoCifrado,
            Marcacoes = voto?.MarcacoesCifradas,
            RegistradoPorEmissor = novo.Pessoa.Emissor,
            RegistradoPorContaId = novo.Pessoa.ContaId,
            RegistradoEm = JanelaDeTempo.EmUtc(novo.Instante)!.Value,
        };

    private static void ConferirVoto(RegistroDeVotoNovo novo, VotoPreparado? voto)
    {
        if (voto?.EmClaro.Conteudo.Sentido != novo.Sentido)
        {
            throw new ArgumentException("O voto preparado não corresponde ao registro.", nameof(voto));
        }

        if (voto is { EmClaro.ComprovantesLidos.Count: 0 })
        {
            throw new ArgumentException("O voto exige os comprovantes dos envios lidos.", nameof(voto));
        }
    }
}
