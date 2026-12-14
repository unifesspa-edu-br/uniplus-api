namespace Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;

using Abstractions;

using Domain.Entities;
using Domain.Enums;
using Domain.ProcessosSeletivos.Formularios;

public sealed class ApuracaoDaConclusaoNoEnvio(IEnviosDeFormulario envios, IConclusoesDeFase conclusoes)
{
    public async Task RegistrarAsync(
        EnvioConferido envio, IReadOnlyCollection<string> formulariosDoEnvio, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(envio);
        EnvioPreparado pedido = envio.Entrada.Pedido;
        Inscricao inscricao = pedido.Inscricao;
        IReadOnlyList<EnvioDeFormulario> anteriores = await envios.PorInscricaoAsync(
            inscricao.ProcessoSeletivoId, inscricao.Id, cancellationToken).ConfigureAwait(false);
        foreach (FaseCronograma fase in pedido.Contexto.Configuracao.Fases)
        {
            CodigoDoFormulario[] obrigatorios = [.. pedido.Contexto.Configuracao.FormulariosQueServemAInscricao
                .Where(f => f.FaseId == fase.Id).Select(f => f.Codigo)];
            CodigoDoFormulario[] preparados = [.. obrigatorios.Where(c => formulariosDoEnvio.Contains(c.Valor))];
            if (!CumpridaComNovoEnvio(fase.Chave.Valor, obrigatorios, preparados, anteriores)) continue;
            await conclusoes.AdicionarSeAusenteAsync(inscricao.Id, fase.Chave,
                new ConclusaoDeFase(inscricao.Formulario.VersaoFormularioId, pedido.Instante, OrigemDaConclusaoDeFase.Envio), cancellationToken).ConfigureAwait(false);
        }
    }

    internal static bool CumpridaComNovoEnvio(string fase, IEnumerable<CodigoDoFormulario> obrigatorios,
        IEnumerable<CodigoDoFormulario> preparados, IReadOnlyList<EnvioDeFormulario> anteriores)
    {
        HashSet<string> codigosAnteriores = anteriores.Select(e => e.FormularioCodigo).ToHashSet(StringComparer.Ordinal);
        CodigoDoFormulario[] novos = [.. preparados.Where(c => !codigosAnteriores.Contains(c.Valor))];
        if (novos.Length == 0) return false;
        HashSet<CodigoDoFormulario> enviados = EnviosDaFase.Codigos(fase, obrigatorios, anteriores);
        enviados.UnionWith(novos);
        return obrigatorios.Any() && ConclusaoDaFase.Cumprida(obrigatorios, enviados);
    }
}
