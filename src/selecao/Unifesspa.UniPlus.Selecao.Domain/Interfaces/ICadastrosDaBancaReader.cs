namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;

/// <summary>Consulta dos cadastros que a banca recebeu, sem os carregar para alterar.</summary>
public interface ICadastrosDaBancaReader
{
    Task<PaginaDeCadastros> ListarAsync(PedidoDeCadastros pedido, CancellationToken cancellationToken);

    /// <summary>
    /// O cadastro, com a versão da linha da avaliação, ou nulo quando ele não existe, é de outra banca ou a pessoa não o vê.
    /// </summary>
    Task<CadastroRecebido?> ObterAsync(CadastrosVisiveis visiveis, Guid avaliacaoId, CancellationToken cancellationToken);

    /// <summary>Cada chamada e cada modalidade dos cadastros que a pessoa vê, sem repetição.</summary>
    Task<IReadOnlyList<OrigemDosCadastros>> ListarOrigensAsync(CadastrosVisiveis visiveis, CancellationToken cancellationToken);

    /// <summary>Quantos cadastros em análise estão com cada designação informada; a que não tem nenhum fica fora do resultado.</summary>
    Task<IReadOnlyDictionary<Guid, int>> ContarEmAnaliseAsync(IReadOnlyCollection<Guid> designacaoIds, CancellationToken cancellationToken);
}

/// <summary>Os cadastros da banca que a pessoa vê: todos ou só os disponíveis e os que estão com ela.</summary>
/// <param name="BancaId">A banca que recebeu os cadastros.</param>
/// <param name="DesignacaoId">A designação de quem consulta.</param>
/// <param name="Todos">Se a pessoa vê também os cadastros que estão com outras.</param>
public sealed record CadastrosVisiveis(Guid BancaId, Guid DesignacaoId, bool Todos);

/// <summary>O que quem consulta escolheu ver; cada filtro nulo não restringe.</summary>
public sealed record FiltroDeCadastros(SituacaoDoCadastroNaBanca? Situacao, string? Modalidade, Guid? ChamadaId);

public sealed record PaginaPedida(string? AfterSortKey, Guid? AfterId, int Limit, PaginationDirection Direction, bool IncluirTotal);

public sealed record PedidoDeCadastros(CadastrosVisiveis Visiveis, FiltroDeCadastros Filtro, PaginaPedida Pagina);

/// <summary>A avaliação e o encaminhamento que a trouxe à banca.</summary>
public sealed record CadastroRecebido(AvaliacaoDaConvocacao Avaliacao, EncaminhamentoDaConvocacao Encaminhamento)
{
    /// <summary>
    /// A versão da linha da avaliação no banco, a do controle de concorrência, lida junto com ela. Só
    /// <see cref="ICadastrosDaBancaReader.ObterAsync"/> a preenche.
    /// </summary>
    public uint VersaoDaAvaliacao { get; init; }
}

public sealed record PaginaDeCadastros(IReadOnlyList<CadastroRecebido> Itens, (string SortKey, Guid Id)? Anterior,
    (string SortKey, Guid Id)? Proximo, int? Total);

/// <summary>Uma chamada de que a banca recebeu cadastros, com o número dela, a versão da configuração que ela segue e uma modalidade.</summary>
public sealed record OrigemDosCadastros(Guid ChamadaId, NumeroDaChamada NumeroDaChamada, Guid VersaoConfiguracaoId, string Modalidade);
