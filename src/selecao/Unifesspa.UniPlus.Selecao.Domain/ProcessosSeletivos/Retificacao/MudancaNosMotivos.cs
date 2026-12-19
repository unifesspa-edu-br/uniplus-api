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
    internal IReadOnlyList<MotivoComLugar> DoLugarRetirado { get; init; } = [];

    internal IReadOnlyList<MotivoComLugar> RetiradosAceitos(FasesIniciadas fasesIniciadas) =>
        [.. Retirados.Where(m => AceitaRetirada(m, fasesIniciadas)), .. DoLugarRetirado];

    internal static bool AceitaRetirada(MotivoComLugar motivo, FasesIniciadas fasesIniciadas) =>
        !fasesIniciadas.AvaliacaoComecou(motivo.Lugar);

    internal static MudancaNosMotivos Apurar(IReadOnlyList<MotivoNoDocumento> publicados,
        IReadOnlyList<MotivoNoDocumento> enviados, ConfiguracaoDeclarada configuracao, ConfiguracaoPublicada basePublicada,
        AlteracoesDoDocumento? alteracoes = null)
    {
        IReadOnlySet<string> fases = alteracoes?.ChavesDasFasesRetiradas ?? new HashSet<string>(StringComparer.Ordinal);
        IReadOnlySet<string> etapas = alteracoes?.ChavesDasEtapasRetiradas ?? new HashSet<string>(StringComparer.Ordinal);
        bool LugarRetirado(MotivoNoDocumento m) => (m.FaseChave is not null && fases.Contains(m.FaseChave))
            || (m.EtapaChave is not null && etapas.Contains(m.EtapaChave));
        (IReadOnlyList<MotivoNoDocumento> incluidos, IReadOnlyList<MotivoNoDocumento> retirados, _) =
            Separar([.. publicados.Where(m => !LugarRetirado(m))], [.. enviados.Where(m => !LugarRetirado(m))]);
        return new(Resolver(incluidos, configuracao.Cronograma, configuracao.Avaliacao), ResolverPublicados(retirados, basePublicada),
            [.. incluidos.Where(m => m.LugarEm(configuracao.Cronograma, configuracao.Avaliacao) is null)])
        { DoLugarRetirado = ResolverPublicados(publicados.Where(LugarRetirado), basePublicada) };
    }

    internal static (IReadOnlyList<MotivoNoDocumento> Incluidos, IReadOnlyList<MotivoNoDocumento> Retirados, IReadOnlyList<MotivoNoDocumento> Mantidos) Separar(
        IReadOnlyList<MotivoNoDocumento> publicados, IReadOnlyList<MotivoNoDocumento> enviados)
    {
        List<MotivoNoDocumento> restantes = [.. publicados];
        List<MotivoNoDocumento> incluidos = [];
        List<MotivoNoDocumento> mantidos = [];
        foreach (MotivoNoDocumento enviado in enviados)
        {
            int indice = restantes.FindIndex(anterior => MesmaIdentidade(anterior, enviado));
            if (indice < 0) incluidos.Add(enviado);
            else
            {
                mantidos.Add(enviado);
                restantes.RemoveAt(indice);
            }
        }
        return (incluidos, restantes, mantidos);
    }

    internal static bool MesmaIdentidade(MotivoNoDocumento a, MotivoNoDocumento b) =>
        a.FaseChave == b.FaseChave && a.EtapaChave == b.EtapaChave
        && a.TipoDeDecisaoCodigo == b.TipoDeDecisaoCodigo && a.Codigo == b.Codigo;

    private static IReadOnlyList<MotivoComLugar> ResolverPublicados(IEnumerable<MotivoNoDocumento> motivos, ConfiguracaoPublicada publicada) =>
        [.. motivos.Select(m => new MotivoComLugar(m, m.LugarEm(publicada.Cronograma, publicada.Avaliacao)
            ?? throw new InvalidOperationException("O lugar do motivo publicado não consta da versão publicada.")))];

    private static IReadOnlyList<MotivoComLugar> Resolver(IEnumerable<MotivoNoDocumento> motivos, CronogramaDeclarado cronograma, AvaliacaoDeclarada avaliacao) =>
        [.. motivos.Select(m => (Motivo: m, Lugar: m.LugarEm(cronograma, avaliacao)))
            .Where(static p => p.Lugar is not null).Select(static p => new MotivoComLugar(p.Motivo, p.Lugar!))];
}
