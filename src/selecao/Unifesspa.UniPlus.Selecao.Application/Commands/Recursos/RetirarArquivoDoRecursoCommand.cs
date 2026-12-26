namespace Unifesspa.UniPlus.Selecao.Application.Commands.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Retira um arquivo do recurso da própria pessoa, enquanto o prazo está aberto.</summary>
public sealed record RetirarArquivoDoRecursoCommand(Guid ProcessoSeletivoId, Guid PrazoId, Guid ArquivoId) : ICommand<Result>;
