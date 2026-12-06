namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Fada;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O Fator de Atenuação das Desigualdades de Acesso (FADA) (UNI-REQ-0015): aplicar exige a
/// configuração, não aplicar a recusa, e a área nova não pode deixar de fora um município que uma
/// condição viva ainda cita.
/// </summary>
internal static class RegrasDoFada
{
    internal static Result Conferir(ConfiguracaoDeclarada configuracao, bool aplica, ConfiguracaoDoFada? configuracaoDoFada)
    {
        if (DeclaracaoDoFada.Recusa(aplica, configuracaoDoFada is not null) is { } recusa)
        {
            return Result.Failure(recusa);
        }

        IEnumerable<string> municipios = (configuracaoDoFada?.Municipios ?? []).Select(static municipio => municipio.CodigoIbge);
        IReadOnlyList<FieldError> recusas = PendenciasDosDados.RecusasDeMunicipioDoFadaForaDaArea(configuracao, municipios);
        return recusas.Count == 0 ? Result.Success() : Result.ValidationFailure(recusas);
    }
}
