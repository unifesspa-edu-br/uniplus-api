namespace Unifesspa.UniPlus.Selecao.Application.Commands.ManifestacoesDeInteresse;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Define o prazo da manifestação de interesse de uma chamada, ou altera o que ela já tem (UNI-REQ-0503). O início e o fim
/// substituem os atuais por inteiro; iguais aos atuais, nada se grava.
/// </summary>
public sealed record DefinirPrazoDaManifestacaoCommand(
    Guid ProcessoSeletivoId, Guid FaseId, int NumeroDaChamada, DateTimeOffset? Inicio, DateTimeOffset? Fim) : ICommand<Result>;
