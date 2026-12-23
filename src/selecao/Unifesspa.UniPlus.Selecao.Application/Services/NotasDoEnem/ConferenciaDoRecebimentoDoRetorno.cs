namespace Unifesspa.UniPlus.Selecao.Application.Services.NotasDoEnem;

using Commands.NotasDoEnem;

using Domain.Enums;
using Domain.Errors;

using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;

/// <summary>O que impede receber o arquivo de retorno do INEP, com todas as causas de uma vez.</summary>
public sealed class ConferenciaDoRecebimentoDoRetorno(IResolvedorFusoInstitucional fuso, ConferenciaDoArquivoDepoisDaPublicacao depoisDaPublicacao)
{
    /// <param name="arquivoNovo">Se o conteúdo do arquivo ainda não foi importado para o processo, a etapa e a edição.</param>
    public async Task<List<FieldError>> ConferirAsync(EscopoDeNotasDoEnem escopo, Guid faseId, DateTimeOffset agora,
        EfeitoDoRecebimentoDoRetorno efeito, bool arquivoNovo, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(escopo);
        List<FieldError> recusas = DaFaseEDoEnvio(escopo, faseId, agora, efeito);
        if (arquivoNovo && await depoisDaPublicacao.DoArquivoNovoAsync(escopo, cancellationToken).ConfigureAwait(false) is { } publicacao)
        {
            recusas.Add(new FieldError(null, publicacao));
        }

        return recusas;
    }

    private List<FieldError> DaFaseEDoEnvio(EscopoDeNotasDoEnem escopo, Guid faseId, DateTimeOffset agora, EfeitoDoRecebimentoDoRetorno efeito)
    {
        List<FieldError> recusas = [];
        if (ResolvedorDoEscopoDeNotasDoEnem.ConferirPeriodoDaFase(escopo, faseId, agora) is { } periodo)
            recusas.Add(new FieldError(null, periodo));
        if (ResolvedorDoEscopoDeNotasDoEnem.ConferirInscricoesEncerradas(escopo, agora, fuso) is { } encerramento)
        {
            recusas.Add(new FieldError(null, encerramento));
        }
        if (efeito == EfeitoDoRecebimentoDoRetorno.RecusarEnvioSuperado)
        {
            recusas.Add(new FieldError(null, new DomainError(NotasDoEnemErrorCodes.RetornoDeEnvioSuperado,
                "O envio informado foi substituído por um envio mais recente. Importe o retorno do envio atual.")));
        }
        return recusas;
    }
}
