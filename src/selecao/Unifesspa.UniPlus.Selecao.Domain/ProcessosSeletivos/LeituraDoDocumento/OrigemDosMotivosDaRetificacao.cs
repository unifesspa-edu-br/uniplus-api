namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Relaciona a ordem de exportação dos motivos à ordem do documento recebido.</summary>
public static class OrigemDosMotivosDaRetificacao
{
    public static OrigemNoDocumento Das(DeclaracoesDoDocumento declaracoes, ConfiguracaoDeclarada configuracao, IReadOnlySet<int> posicoesNovas, IReadOnlySet<int> adotadas)
    {
        ArgumentNullException.ThrowIfNull(declaracoes);
        ArgumentNullException.ThrowIfNull(configuracao);
        Entrada[] entradas = [.. declaracoes.MotivosDeDecisao.Where(m => !posicoesNovas.Contains(m.PosicaoNoDocumento) || adotadas.Contains(m.PosicaoNoDocumento)).Select(m => Resolver(m, configuracao)).OfType<Entrada>()];
        return OrigemNoDocumento.DaLista(LeituraDosMotivosDoDocumento.Lista,
            [.. entradas.Select(e => (e, e.Posicao))],
            static itens => OrdemDosMotivosNaExportacao.Ordenar(itens, static e => e.Tipo, static e => e.Codigo, static e => e.Lugar), []);
    }

    private static Entrada? Resolver(MotivoNoDocumento motivo, ConfiguracaoDeclarada configuracao)
    {
        Result<TipoMotivoDeDecisao> tipo = TipoDoMotivoInformado.Converter(motivo.TipoDeDecisaoCodigo);
        LugarDaDecisao? lugar = Lugar(motivo, configuracao);
        return tipo.IsSuccess && motivo.Codigo is not null && lugar is not null
            ? new(motivo.PosicaoNoDocumento, tipo.Value, motivo.Codigo, lugar) : null;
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
