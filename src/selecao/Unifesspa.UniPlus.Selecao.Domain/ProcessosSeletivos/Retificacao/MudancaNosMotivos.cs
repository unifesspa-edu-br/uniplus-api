namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed record MotivoComLugar(MotivoNoDocumento Motivo, LugarDaDecisao Lugar)
{
    internal bool Corresponde(MotivoDeDecisaoDoProcesso escolhido) =>
        escolhido.Lugar == Lugar && escolhido.Codigo.Valor == Motivo.Codigo
        && TipoDoMotivoInformado.Converter(Motivo.TipoDeDecisaoCodigo).Value == escolhido.Tipo;
}

internal sealed record MudancaNosMotivos(IReadOnlyList<MotivoComLugar> Incluidos, IReadOnlyList<MotivoComLugar> Retirados, IReadOnlyList<MotivoNoDocumento> SemLugar)
{
    internal IReadOnlyList<MotivoComLugar> RetiradosAceitos(FasesIniciadas fasesIniciadas) =>
        [.. Retirados.Where(m => AceitaRetirada(m, fasesIniciadas))];

    internal static bool AceitaRetirada(MotivoComLugar motivo, FasesIniciadas fasesIniciadas) =>
        !fasesIniciadas.AvaliacaoComecou(motivo.Lugar);

    internal static MudancaNosMotivos Apurar(IReadOnlyList<MotivoNoDocumento> publicados,
        IReadOnlyList<MotivoNoDocumento> enviados, ConfiguracaoDeclarada configuracao, ConfiguracaoPublicada basePublicada)
    {
        List<MotivoNoDocumento> restantes = [.. publicados];
        List<MotivoNoDocumento> incluidos = [];
        foreach (MotivoNoDocumento enviado in enviados)
        {
            int indice = restantes.FindIndex(anterior => MesmaIdentidade(anterior, enviado));
            if (indice < 0) incluidos.Add(enviado);
            else restantes.RemoveAt(indice);
        }
        return new(Resolver(incluidos, configuracao.Cronograma, configuracao.Avaliacao), ResolverPublicados(restantes, basePublicada),
            [.. incluidos.Where(m => Lugar(m, configuracao.Cronograma, configuracao.Avaliacao) is null)]);
    }

    internal static bool MesmaIdentidade(MotivoNoDocumento a, MotivoNoDocumento b) =>
        a.FaseChave == b.FaseChave && a.EtapaChave == b.EtapaChave
        && a.TipoDeDecisaoCodigo == b.TipoDeDecisaoCodigo && a.Codigo == b.Codigo;

    private static IReadOnlyList<MotivoComLugar> ResolverPublicados(IEnumerable<MotivoNoDocumento> motivos, ConfiguracaoPublicada publicada) =>
        [.. motivos.Select(m => new MotivoComLugar(m, Lugar(m, publicada.Cronograma, publicada.Avaliacao)
            ?? throw new InvalidOperationException("O lugar do motivo publicado não consta da versão publicada.")))];

    private static IReadOnlyList<MotivoComLugar> Resolver(IEnumerable<MotivoNoDocumento> motivos, CronogramaDeclarado cronograma, AvaliacaoDeclarada avaliacao) =>
        [.. motivos.Select(m => (Motivo: m, Lugar: Lugar(m, cronograma, avaliacao)))
            .Where(static p => p.Lugar is not null).Select(static p => new MotivoComLugar(p.Motivo, p.Lugar!))];

    private static LugarDaDecisao? Lugar(MotivoNoDocumento motivo, CronogramaDeclarado cronograma, AvaliacaoDeclarada avaliacao)
    {
        FaseCronograma? fase = cronograma.CronogramaFases.FirstOrDefault(f => f.Chave.Valor == motivo.FaseChave);
        if (fase is not null) return LugarDaDecisao.DaFase(fase.TipoFaseOrigemId);
        EtapaProcesso? etapa = avaliacao.Etapas.FirstOrDefault(e => e.Chave.Valor == motivo.EtapaChave);
        return etapa is null ? null : LugarDaDecisao.DaEtapa(etapa.Id);
    }
}
