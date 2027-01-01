namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;

/// <summary>Completa o resumo dos envios de uma convocação com o que as pré-análises pediram e com o que o cadastro em análise restringe.</summary>
public sealed class PreAnaliseNoResumo(PedidosEntreguesDaConvocacao entregues, CadastroEmAnaliseNaConvocacao emAnalise)
{
    internal async Task<EnviosNoResumo> CompletarAsync(Guid inscricaoId, ConvocacaoDaPessoa convocacao,
        IEnumerable<FormularioDaChamada> formularios, EnviosNoResumo envios, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        // A situação se lê antes dos pedidos: se a pré-análise se conclui entre as duas leituras, o envio ainda aparece fechado.
        // Na ordem inversa, ele apareceria liberado sem os pedidos que a conclusão acabou de registrar.
        IReadOnlySet<string> fechados = await emAnalise.FechadosAsync(
            inscricaoId, convocacao, envios.Enviados(convocacao.Convocacao.Id, formularios), cancellationToken).ConfigureAwait(false);
        EntregaDaPreAnalise entrega = await entregues
            .LerAsync(inscricaoId, convocacao, instante, cancellationToken).ConfigureAwait(false);
        return envios with
        {
            Pedidos = entrega.PorFormulario(),
            EmAnalise = fechados,
            TemParecerPreliminar = entrega.TemParecerPreliminar,
        };
    }
}
