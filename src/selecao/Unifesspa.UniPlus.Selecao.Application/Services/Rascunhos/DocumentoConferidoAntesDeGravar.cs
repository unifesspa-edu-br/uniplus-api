namespace Unifesspa.UniPlus.Selecao.Application.Services.Rascunhos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

/// <summary>
/// O que se lê do documento antes de gravar o rascunho, sem segurar a trava da linha: a configuração que a leitura montou, com as
/// partes que recusou, e a prova presencial dela já conferida no Geo.
/// </summary>
/// <param name="Lida">A configuração lida do documento, uma só vez.</param>
/// <param name="ProvaPresencial">A prova presencial lida e conferida.</param>
/// <param name="Assinantes">As causas dos assinantes das fases adotadas.</param>
public sealed record DocumentoConferidoAntesDeGravar(
    ConfiguracaoLida Lida, ProvaPresencialConferida ProvaPresencial, IReadOnlyList<FieldError> Assinantes);
