namespace Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;

using Unifesspa.UniPlus.ArquivosEnviados;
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

    public static void ValidarArquivoAdministrativo(ResultadoDaVerificacaoDeArquivo resultado, long tamanhoMaximo)
    {
        Validar(resultado);
        if (resultado.Veredicto == VeredictoDaVerificacao.Recusado && MotivosDeRecusaDoArquivo.DoContrato(resultado.Motivo) is null)
            throw new ResultadoDaVerificacaoInvalidoException($"O resultado do arquivo {resultado.ArquivoId} não traz um motivo válido.");
        if (resultado.Veredicto == VeredictoDaVerificacao.Verificado && !DadosValidos(resultado, tamanhoMaximo))
            throw new ResultadoDaVerificacaoInvalidoException($"O resultado do arquivo {resultado.ArquivoId} não traz dados válidos.");
    }

    private static bool DadosValidos(ResultadoDaVerificacaoDeArquivo resultado, long tamanhoMaximo)
    {
        if (resultado.TamanhoBytes is not { } tamanho || FormatosDoContratoDoVerificador.DoContrato(resultado.Formato) is null) return false;
        try { DadosDoArquivoVerificado.ConferirTamanhoEHash(tamanho, tamanhoMaximo, resultado.HashSha256!); }
        catch (ArgumentException) { return false; }
        return true;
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
