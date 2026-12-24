namespace Unifesspa.UniPlus.Selecao.Application.Services.NotasDoEnem;

using Domain.Entities;
using Domain.Enums;
using Domain.Errors;

using Kernel.Results;

/// <summary>O que já se sabe do arquivo de retorno na parte informada, e o efeito que o recebimento dele teria.</summary>
/// <param name="Lote">A importação anterior do mesmo arquivo; nula quando ele nunca foi importado.</param>
/// <param name="Recebimento">O recebimento anterior do arquivo nesta parte, se houve.</param>
/// <param name="Efeito">O que receber o arquivo agora faria.</param>
/// <param name="DoUltimoEnvio">Se o envio informado é o mais recente da edição.</param>
public sealed record EstadoDoRetornoNaParte(LoteDeNotasDoEnem? Lote, RecebimentoDeParteDoEnvio? Recebimento,
    EfeitoDoRecebimentoDoRetorno Efeito, bool DoUltimoEnvio)
{
    /// <summary>Por que o arquivo ainda não importado não é mais aceito; nula quando ele já foi importado ou o preliminar não saiu.</summary>
    public DomainError? RecusaDepoisDoPreliminar { get; init; }

    /// <summary>Tudo o que o estado impede, na ordem em que é informado.</summary>
    public IEnumerable<DomainError> Recusas => new[] { RecusaDoEnvioSubstituido, RecusaDepoisDoPreliminar }.OfType<DomainError>();

    private DomainError? RecusaDoEnvioSubstituido => Efeito == EfeitoDoRecebimentoDoRetorno.RecusarEnvioSuperado
        ? new DomainError(NotasDoEnemErrorCodes.RetornoDeEnvioSuperado,
            "O envio informado foi substituído por um envio mais recente. Importe o retorno do envio atual.")
        : null;
}
