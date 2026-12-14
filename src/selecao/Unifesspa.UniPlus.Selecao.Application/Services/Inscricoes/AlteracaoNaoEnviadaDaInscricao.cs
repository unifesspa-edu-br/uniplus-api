namespace Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;

using Domain.Entities;
using Domain.Enums;
using DTOs;
using Services.Comprovantes;

public sealed class AlteracaoNaoEnviadaDaInscricao(PrazoDaCorrecaoDoComprovante prazo)
{
    public async Task<AlteracaoNaoEnviadaDto?> LerAsync(Inscricao inscricao, ArquivosDaInscricao arquivos, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(inscricao);
        ArgumentNullException.ThrowIfNull(arquivos);
        if (inscricao.Estado.Situacao != SituacaoInscricao.Enviada) return null;
        string[] formularios = [.. arquivos.FormulariosComArquivoAlterado().Order(StringComparer.Ordinal)];
        if (formularios.Length == 0) return null;
        return new AlteracaoNaoEnviadaDto(formularios, await prazo.LerAsync(inscricao, vale: true, cancellationToken).ConfigureAwait(false));
    }
}
