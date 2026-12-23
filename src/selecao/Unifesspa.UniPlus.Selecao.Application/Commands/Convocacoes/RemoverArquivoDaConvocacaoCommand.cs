namespace Unifesspa.UniPlus.Selecao.Application.Commands.Convocacoes;

using Kernel.Results;

using Services.Convocacoes;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;

/// <summary>Remove um arquivo de um formulário de uma convocação do dono do token, no prazo do formulário.</summary>
public sealed record RemoverArquivoDaConvocacaoCommand(
    Guid ProcessoSeletivoId, FormularioPedido Formulario, Guid ArquivoId) : ICommand<Result>;
