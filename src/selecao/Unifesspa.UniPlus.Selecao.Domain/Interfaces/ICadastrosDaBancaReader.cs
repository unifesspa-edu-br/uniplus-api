namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;

/// <summary>Consulta dos cadastros que a banca recebeu, sem os carregar para alterar.</summary>
public interface ICadastrosDaBancaReader
{
    Task<PaginaDeCadastros> ListarAsync(PedidoDeCadastros pedido, CancellationToken cancellationToken);

    /// <summary>Todos os cadastros da banca que atendem ao filtro, na ordem da lista, sem paginação.</summary>
    Task<IReadOnlyList<CadastroRecebido>> ListarTodosAsync(CadastrosVisiveis visiveis, FiltroDeCadastros filtro, CancellationToken cancellationToken);

    /// <summary>
    /// Os primeiros cadastros da banca, na ordem da lista, que atendem ao filtro e cujo número de inscrição contém o trecho.
    /// </summary>
    Task<IReadOnlyList<CadastroRecebido>> ListarPorNumeroAsync(CadastrosVisiveis visiveis, FiltroDeCadastros filtro, string trechoDoNumero,
        int quantidade, CancellationToken cancellationToken);

    /// <summary>
    /// O cadastro, com a versão da linha da avaliação, ou nulo quando ele não existe, ou é de outra banca.
    /// </summary>
    Task<CadastroRecebido?> ObterAsync(CadastrosVisiveis visiveis, Guid avaliacaoId, CancellationToken cancellationToken);

    /// <summary>Os cadastros que essas bancas receberam na convocação, cada um com a versão da linha da avaliação.</summary>
    Task<IReadOnlyList<CadastroRecebido>> ListarDaConvocacaoAsync(
        Guid convocacaoId, IReadOnlyCollection<Guid> bancaIds, CancellationToken cancellationToken);

    /// <summary>Cada chamada e cada modalidade dos cadastros da banca, sem repetição.</summary>
    Task<IReadOnlyList<OrigemDosCadastros>> ListarOrigensAsync(CadastrosVisiveis visiveis, CancellationToken cancellationToken);

    /// <summary>As versões da configuração que as chamadas da banca seguem, sem repetição.</summary>
    Task<IReadOnlyList<Guid>> ListarVersoesDasChamadasAsync(Guid bancaId, CancellationToken cancellationToken);

    /// <summary>
    /// Quem fez a última conclusão de cada pré-análise dessas convocações, nessas bancas. Não traz o conteúdo da conclusão.
    /// </summary>
    Task<IReadOnlyList<QuemConcluiuAPreAnalise>> ListarQuemConcluiuAPreAnaliseAsync(
        IReadOnlyCollection<Guid> convocacaoIds, IReadOnlyCollection<Guid> bancaIds, CancellationToken cancellationToken);

    /// <summary>Quantos cadastros em análise estão com cada designação informada; a que não tem nenhum fica fora do resultado.</summary>
    Task<IReadOnlyDictionary<Guid, int>> ContarEmAnaliseAsync(IReadOnlyCollection<Guid> designacaoIds, CancellationToken cancellationToken);
}

/// <summary>Os cadastros que a banca recebeu. Toda pessoa com designação vigente nela os vê na lista.</summary>
/// <param name="BancaId">A banca que recebeu os cadastros.</param>
public sealed record CadastrosVisiveis(Guid BancaId)
{
    /// <summary>
    /// As versões da configuração em que a banca decide por votação. O cadastro da chamada que segue uma delas nunca fica disponível.
    /// </summary>
    public IReadOnlyCollection<Guid> VersoesComVotacao { get; init; } = [];
}

/// <summary>O que quem consulta escolheu ver; cada filtro nulo não restringe.</summary>
public sealed record FiltroDeCadastros(SituacaoDoCadastroNaBanca? Situacao, string? Modalidade, Guid? ChamadaId)
{
    /// <summary>Só os cadastros que estão com esta designação.</summary>
    public Guid? DesignacaoId { get; init; }
}

public sealed record PaginaPedida(string? AfterSortKey, Guid? AfterId, int Limit, PaginationDirection Direction, bool IncluirTotal);

public sealed record PedidoDeCadastros(CadastrosVisiveis Visiveis, FiltroDeCadastros Filtro, PaginaPedida Pagina);

/// <summary>A avaliação e o encaminhamento que a trouxe à banca.</summary>
public sealed record CadastroRecebido(AvaliacaoDaConvocacao Avaliacao, EncaminhamentoDaConvocacao Encaminhamento)
{
    /// <summary>
    /// A versão da linha da avaliação no banco, a do controle de concorrência, lida junto com ela. Só
    /// <see cref="ICadastrosDaBancaReader.ObterAsync"/> e <see cref="ICadastrosDaBancaReader.ListarDaConvocacaoAsync"/> a preenchem.
    /// </summary>
    public uint VersaoDaAvaliacao { get; init; }
}

public sealed record PaginaDeCadastros(IReadOnlyList<CadastroRecebido> Itens, (string SortKey, Guid Id)? Anterior,
    (string SortKey, Guid Id)? Proximo, int? Total);

/// <summary>Uma chamada de que a banca recebeu cadastros, com o número dela, a versão da configuração que ela segue e uma modalidade.</summary>
public sealed record OrigemDosCadastros(Guid ChamadaId, NumeroDaChamada NumeroDaChamada, Guid VersaoConfiguracaoId, string Modalidade);

public sealed record QuemConcluiuAPreAnalise(Guid ConvocacaoId, Guid BancaId, string Emissor, string ContaId);
