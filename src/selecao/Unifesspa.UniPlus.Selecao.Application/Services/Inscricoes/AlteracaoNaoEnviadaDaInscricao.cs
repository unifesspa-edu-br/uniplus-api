namespace Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;

using Domain.Entities;
using Domain.Enums;

using DTOs;

internal static class AlteracaoNaoEnviadaDaInscricao
{
    public static AlteracaoNaoEnviadaDto? Ler(Inscricao inscricao, ArquivosDaInscricao arquivos)
    {
        ArgumentNullException.ThrowIfNull(inscricao);
        ArgumentNullException.ThrowIfNull(arquivos);
        if (inscricao.Estado.Situacao != SituacaoInscricao.Enviada) return null;
        string[] formularios = [.. arquivos.FormulariosComArquivoAlterado().Order(StringComparer.Ordinal)];
        if (formularios.Length == 0) return null;
        return new AlteracaoNaoEnviadaDto(formularios);
    }
}
