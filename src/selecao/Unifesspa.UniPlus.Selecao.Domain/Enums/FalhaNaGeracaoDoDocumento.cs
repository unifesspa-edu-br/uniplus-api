namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Por que a geração de um documento do resultado falhou.</summary>
public enum FalhaNaGeracaoDoDocumento
{
    [CodigoDeContrato("SERVICO_INDISPONIVEL", "Um serviço necessário para gerar ou guardar o arquivo está indisponível")]
    ServicoIndisponivel = 1,

    [CodigoDeContrato("TEMPO_ESGOTADO", "A geração passou do prazo máximo")]
    TempoEsgotado = 2,

    [CodigoDeContrato("ARQUIVO_NAO_GERADO", "O arquivo não pôde ser montado")]
    ArquivoNaoGerado = 3,
}
