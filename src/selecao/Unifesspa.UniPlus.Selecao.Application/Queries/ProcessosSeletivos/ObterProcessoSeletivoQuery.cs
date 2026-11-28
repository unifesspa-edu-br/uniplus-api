namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;

using DTOs;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Consulta um Processo Seletivo (com toda a configuração) pelo
/// <see cref="Id"/>. O processo que não existe, e a versão publicada que o codec não lê, voltam como recusa; quem expõe o
/// processo na API é <see cref="LerProcessoSeletivoQuery"/>.
/// </summary>
public sealed record ObterProcessoSeletivoQuery(Guid Id) : IQuery<Result<ProcessoSeletivoDto>>;
