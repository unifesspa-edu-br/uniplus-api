namespace Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>Os dados do ato de convocação que publica uma chamada, como foram informados: o que falta vem nulo.</summary>
/// <param name="ProcessoSeletivoId">O processo da chamada.</param>
/// <param name="FaseId">A fase da chamada na versão vigente do edital.</param>
/// <param name="Numero">Número que o documento declara, quando tem.</param>
/// <param name="DataDoAto">Data que o documento declara.</param>
/// <param name="Assinante">Quem assina o ato.</param>
/// <param name="DocumentoPrincipalId">O PDF do ato, já enviado e confirmado.</param>
/// <param name="Anexos">Os anexos, na ordem em que o ato os apresenta.</param>
public sealed record PedidoDoAtoDaChamada(
    Guid ProcessoSeletivoId,
    Guid FaseId,
    string? Numero,
    DateOnly? DataDoAto,
    string? Assinante,
    Guid? DocumentoPrincipalId,
    IReadOnlyList<AnexoDoAtoDaChamada> Anexos);

/// <summary>Um anexo do ato de convocação: o documento já confirmado e o nome do arquivo no download.</summary>
public sealed record AnexoDoAtoDaChamada(Guid? DocumentoId, string? Nome);
