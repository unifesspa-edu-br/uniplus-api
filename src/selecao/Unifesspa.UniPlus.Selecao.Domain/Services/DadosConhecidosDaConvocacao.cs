namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using System.Text.Json;

using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Os dados de uma pessoa convocada que não vêm das respostas dela: a modalidade da convocação e o vínculo ativo de graduação. As
/// condições das exigências de documento se avaliam com os mesmos dados no formulário da pessoa e na análise da banca.
/// </summary>
internal static class DadosConhecidosDaConvocacao
{
    /// <param name="modalidade">O código da modalidade em que a pessoa foi convocada.</param>
    /// <param name="vinculo">
    /// O que o sistema acadêmico respondeu. Nulo, o dado não entra: a exigência que depende dele fica sem decisão, e nunca dispensada.
    /// </param>
    internal static Dictionary<string, DadoResolvido> De(string modalidade, VinculoVerificado? vinculo)
    {
        Dictionary<string, DadoResolvido> conhecidos = ModalidadeDoCandidato.SoAModalidade(modalidade);
        if (vinculo is not null)
        {
            conhecidos[ExigenciasDoVinculoAtivo.CodigoDoDado] = DadoResolvido.Resolvido(JsonSerializer.SerializeToElement(vinculo.PossuiVinculo));
        }

        return conhecidos;
    }
}
