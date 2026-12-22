namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Ordenacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Um formulário obrigatório sem prazo de envio numa chamada.</summary>
/// <param name="Formulario">O formulário.</param>
/// <param name="PeloFim">Se é o fim que ele declara que impede; senão, é o início.</param>
public sealed record FormularioImpedido(FormularioProcesso Formulario, bool PeloFim);

/// <summary>
/// Há prazo utilizável quando o fim efetivo é posterior ao início efetivo e à publicação da chamada (ADR-0187).
/// Só o formulário obrigatório da fase da chamada conta.
/// </summary>
public static class FormulariosImpedidosNaChamada
{
    public static IReadOnlyList<FormularioImpedido> Listar(
        IEnumerable<FormularioProcesso> formularios, Guid faseId, JanelaDeTempo periodoDaChamada, DateTimeOffset publicacao)
    {
        ArgumentNullException.ThrowIfNull(formularios);
        DateTimeOffset publicadaEm = JanelaDeTempo.EmUtc(publicacao)!.Value;

        return [.. OrdemDaConfiguracao.Formularios(formularios)
            .Where(formulario => formulario.Obrigatorio && formulario.FaseId == faseId)
            .Where(formulario => !Utilizavel(PrazoEfetivoDaConvocacao.Calcular(formulario, periodoDaChamada, []), publicadaEm))
            .Select(static formulario => new FormularioImpedido(formulario, formulario.PrazoDeEnvio?.Fim is not null))];
    }

    private static bool Utilizavel(JanelaDeTempo prazo, DateTimeOffset publicacao) =>
        prazo.Fim > prazo.Inicio && prazo.Fim > publicacao;
}
