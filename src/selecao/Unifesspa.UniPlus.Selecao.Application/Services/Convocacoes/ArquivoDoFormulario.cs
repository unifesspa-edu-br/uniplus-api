namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using Domain.Entities;
using Domain.ValueObjects;

using Kernel.Results;

/// <summary>
/// Um arquivo já reconhecido como desta inscrição e do formulário pedido, com o que se leu para agir sobre ele: os arquivos das
/// convocações, o instante lido depois da trava e a recusa do prazo do formulário nesse instante.
/// </summary>
internal sealed record ArquivoDoFormulario(
    Inscricao Inscricao,
    ArquivoDaApresentacao Arquivo,
    ArquivosDaInscricao Arquivos,
    CorrecoesDaInscricao Correcoes,
    DateTimeOffset Instante,
    DomainError? ForaDoPrazo);
