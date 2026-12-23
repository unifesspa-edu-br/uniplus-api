namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using Domain.Entities;

/// <summary>
/// Um arquivo já reconhecido como desta inscrição e do formulário pedido, com o que se leu para agir sobre ele.
/// </summary>
internal sealed record ArquivoDoFormulario(Inscricao Inscricao, ArquivoDaApresentacao Arquivo, ArquivosLidosDaConvocacao Lidos);
