namespace Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;

using Abstractions;

using Domain.Entities;
using Domain.Enums;
using Domain.ProcessosSeletivos.Formularios;

internal static class ApuracaoDaConclusaoNoEnvio
{
    public static async Task RegistrarAsync(
        EnvioConferido envio, IEnviosDeFormulario envios, IConclusoesDeFase conclusoes, CancellationToken cancellationToken)
    {
        EnvioPreparado pedido = envio.Entrada.Pedido;
        Inscricao inscricao = pedido.Inscricao;
        IReadOnlyList<EnvioDeFormulario> anteriores = await envios.PorInscricaoAsync(
            inscricao.ProcessoSeletivoId, inscricao.Id, cancellationToken).ConfigureAwait(false);
        foreach (FaseCronograma fase in pedido.Contexto.Configuracao.Fases)
        {
            CodigoDoFormulario[] obrigatorios = [.. pedido.Contexto.Configuracao.FormulariosQueServemAInscricao
                .Where(f => f.FaseId == fase.Id).Select(f => f.Codigo)];
            IReadOnlyDictionary<string, string> fases = inscricao.Formulario.FormulariosDasRespostas.FasesDosFormularios;
            CodigoDoFormulario[] preparados = [.. obrigatorios.Where(c => fases.GetValueOrDefault(c.Valor) == fase.Chave.Valor)];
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
        HashSet<CodigoDoFormulario> enviados = anteriores.Where(e => e.FaseChave == fase)
            .Select(e => CodigoDoFormulario.Criar(e.FormularioCodigo)).Where(r => r.IsSuccess)
            .Select(r => r.Value!).Concat(novos).ToHashSet();
        return obrigatorios.Any() && ConclusaoDaFase.Cumprida(obrigatorios, enviados);
    }
}
