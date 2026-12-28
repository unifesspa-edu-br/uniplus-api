namespace Unifesspa.UniPlus.Selecao.Application.Services.Portarias;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;

/// <summary>Junta às recusas do domínio as que dependem da versão publicada e das outras portarias do processo.</summary>
internal static class RecusasDaPortaria
{
    internal static FieldError[] Juntar(
        IReadOnlyList<FieldError> doDominio, AnalisesComAcesso acesso, DadosDaPortaria dados, bool numeroRepetido)
    {
        List<FieldError> erros = [.. doDominio];
        if (dados.Analises.Any(id => !acesso.Existe(id)) && !erros.Exists(erro => erro.Field == "analises"))
        {
            erros.Add(new("analises", PortariaErrors.AnaliseInvalida()));
        }

        if (numeroRepetido)
        {
            erros.Add(new("numero", PortariaErrors.NumeroRepetido()));
        }

        return [.. erros];
    }
}
