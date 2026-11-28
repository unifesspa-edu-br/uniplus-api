namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.ValueObjects;

using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;

/// <summary>
/// Retifica um processo já publicado pelo envio único do documento da configuração (UNI-REQ-0019, ADR-0101, ADR-0174): emite
/// o Edital de retificação sucedendo o vigente, com motivo obrigatório, e sucede a <c>VersaoConfiguracao</c> corrente, tudo na
/// mesma transação; a versão anterior permanece imutável. O ator (<c>IUserContext.UserId</c>) nunca é entrada do comando: vem
/// do contexto autenticado. O Edital sucedido é o vigente do próprio agregado, resolvido no servidor.
/// </summary>
/// <param name="Precondicao">
/// O <c>If-Match</c> com o ETag da versão que a pessoa leu na exportação; a versão vigente que não o tem é recusada.
/// </param>
/// <param name="Configuracao">O texto do documento inteiro da configuração, como a pessoa o devolve depois de alterá-lo.</param>
/// <param name="Edital">O número, o período de inscrição quando a configuração não o ancora numa fase, o documento confirmado e os anexos.</param>
public sealed record RetificarProcessoSeletivoCommand(
    Guid ProcessoSeletivoId,
    PrecondicaoIfMatch Precondicao,
    string? Configuracao,
    string? Motivo,
    EditalDeclarado Edital,
    DadosDoAto? Ato) : ICommand<Result<string>>;
