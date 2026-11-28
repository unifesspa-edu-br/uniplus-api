namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Lê do catálogo de motivos de decisão os motivos que o documento cita, numa só consulta para o documento inteiro, e não uma por
/// motivo. Voltam também os motivos desativados, com a situação de cada um: a leitura não recusa o desativado, quem
/// confere a escolha o recusa, como na tela. O que o catálogo não conhece fica de fora. O documento sem motivo não consulta o catálogo.
/// </summary>
public sealed class LeituraDosCadastrosDosMotivosCitados(IMotivoDeDecisaoRepository motivos)
{
    internal async Task<IReadOnlyDictionary<(string TipoDeDecisao, string Codigo), MotivoDoCatalogoCitado>> LerAsync(
        IReadOnlyList<(string Codigo, string TipoDeDecisao)> citados, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(citados);

        if (citados.Count == 0)
        {
            return new Dictionary<(string TipoDeDecisao, string Codigo), MotivoDoCatalogoCitado>();
        }

        IReadOnlyList<MotivoDeDecisao> vivos = await motivos
            .ListarPorCodigosAsync([.. citados.Select(static citado => (citado.Codigo, (string?)citado.TipoDeDecisao))], cancellationToken)
            .ConfigureAwait(false);

        return vivos.ToDictionary(static motivo => (motivo.Tipo.Codigo(), motivo.Codigo.Valor), Citado);
    }

    private static MotivoDoCatalogoCitado Citado(MotivoDeDecisao motivo) =>
        new(motivo.Id, motivo.Tipo, motivo.Codigo.Valor, motivo.Descricao, motivo.Subclassificacao, motivo.Sentido, motivo.Ativo);
}
