namespace Unifesspa.UniPlus.Selecao.Application.Services.ExportacaoDaVersaoPublicada;

using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Kernel.Results;

internal static partial class RecusaDaVersaoPublicadaIlegivel
{
    public static DomainError De(ILogger logger, Guid processo, int versao, string codigo, string referencia, string caminho)
    {
        LogVersaoIlegivel(logger, processo, versao, codigo, referencia, caminho);
        return new(codigo, "A versão publicada não pôde ser lida. Nada foi gravado; avise a equipe de suporte.");
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Documento do processo {Processo} versão {Versao} ilegível: {Codigo}, {Referencia}, {Caminho}")]
    private static partial void LogVersaoIlegivel(ILogger logger, Guid processo, int versao, string codigo, string referencia, string caminho);
}
