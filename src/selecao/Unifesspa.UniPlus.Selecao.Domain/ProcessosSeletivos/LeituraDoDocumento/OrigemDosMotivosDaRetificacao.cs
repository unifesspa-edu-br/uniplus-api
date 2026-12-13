namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Relaciona a ordem de exportação dos motivos à ordem do documento recebido.</summary>
public static class OrigemDosMotivosDaRetificacao
{
    public static OrigemNoDocumento Das(DeclaracoesDoDocumento declaracoes, ConfiguracaoDeclarada configuracao, IReadOnlyList<MotivoNoDocumento> publicados, IReadOnlySet<int> adotadas)
    {
        ArgumentNullException.ThrowIfNull(declaracoes);
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(publicados);
        ArgumentNullException.ThrowIfNull(adotadas);
        Entrada[] entradas = [.. MantidosOuAdotados(declaracoes.MotivosDeDecisao, publicados, adotadas).Select(m => Resolver(m, configuracao))];
        return OrigemNoDocumento.DaLista(LeituraDosMotivosDoDocumento.Lista,
            [.. entradas.Select(e => (e, e.Posicao))],
            static itens => OrdemDosMotivosNaExportacao.Ordenar(itens, static e => e.Tipo, static e => e.Codigo, static e => e.Lugar), []);
    }

    private static IEnumerable<MotivoNoDocumento> MantidosOuAdotados(IReadOnlyList<MotivoNoDocumento> enviados,
        IReadOnlyList<MotivoNoDocumento> publicados, IReadOnlySet<int> adotadas)
    {
        List<MotivoNoDocumento> restantes = [.. enviados];
        foreach (MotivoNoDocumento motivo in publicados)
        {
            int indice = restantes.FindIndex(e => MotivosDaRetificacao.MesmaIdentidade(motivo, e));
            int posicao = indice >= 0 ? restantes[indice].PosicaoNoDocumento : OrigemNoDocumento.SemOrigem;
            if (indice >= 0) restantes.RemoveAt(indice);
            yield return motivo with { PosicaoNoDocumento = posicao };
        }
        foreach (MotivoNoDocumento motivo in restantes.Where(m => adotadas.Contains(m.PosicaoNoDocumento))) yield return motivo;
    }

    private static Entrada Resolver(MotivoNoDocumento motivo, ConfiguracaoDeclarada configuracao)
    {
        Result<TipoMotivoDeDecisao> tipo = TipoDoMotivoInformado.Converter(motivo.TipoDeDecisaoCodigo);
        LugarDaDecisao? lugar = Lugar(motivo, configuracao);
        return tipo.IsSuccess && motivo.Codigo is not null && lugar is not null
            ? new(motivo.PosicaoNoDocumento, tipo.Value, motivo.Codigo, lugar)
            : throw new InvalidOperationException("Não foi possível resolver o motivo de decisão na configuração declarada.");
    }

    private static LugarDaDecisao? Lugar(MotivoNoDocumento motivo, ConfiguracaoDeclarada configuracao)
    {
        FaseCronograma? fase = configuracao.Cronograma.CronogramaFases.FirstOrDefault(f => f.Chave.Valor == motivo.FaseChave);
        if (fase is not null) return LugarDaDecisao.DaFase(fase.TipoFaseOrigemId);
        EtapaProcesso? etapa = configuracao.Avaliacao.Etapas.FirstOrDefault(e => e.Chave.Valor == motivo.EtapaChave);
        return etapa is null ? null : LugarDaDecisao.DaEtapa(etapa.Id);
    }

    private sealed record Entrada(int Posicao, TipoMotivoDeDecisao Tipo, string Codigo, LugarDaDecisao Lugar);
}
