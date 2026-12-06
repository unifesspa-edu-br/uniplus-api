namespace Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;

using Unifesspa.UniPlus.Verificador.Contratos;

public static class ConferenciaDoResultadoDaVerificacao
{
    public static void Validar(ResultadoDaVerificacaoDeArquivo resultado)
    {
        ArgumentNullException.ThrowIfNull(resultado);
        ValidarVeredicto(resultado);
        if (resultado.Veredicto == VeredictoDaVerificacao.Verificado && string.IsNullOrWhiteSpace(resultado.HashSha256))
        {
            throw new ResultadoDaVerificacaoInvalidoException(
                $"O resultado \"verificado\" do arquivo {resultado.ArquivoId} não traz o SHA-256.");
        }
    }

    private static void ValidarVeredicto(ResultadoDaVerificacaoDeArquivo resultado)
    {
        if (resultado.Veredicto is not (VeredictoDaVerificacao.Verificado or VeredictoDaVerificacao.Recusado
            or VeredictoDaVerificacao.ReenvioNecessario))
        {
            throw new ResultadoDaVerificacaoInvalidoException(
                $"O resultado do arquivo {resultado.ArquivoId} traz o veredicto {resultado.Veredicto}, que não é um veredicto.");
        }
    }
}
