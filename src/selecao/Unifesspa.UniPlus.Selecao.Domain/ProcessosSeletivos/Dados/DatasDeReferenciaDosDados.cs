namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Referencias;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Resolve a origem da data dos dados citados e confere cada origem uma só vez.</summary>
public static class DatasDeReferenciaDosDados
{
    internal sealed record Origem(FaseCronograma? Fase, ReferenciaTemporalDados? Referencia, IReadOnlyList<string> Dados);

    internal static IReadOnlyList<Origem> Origens(ConfiguracaoDeclarada configuracao, CadastrosDaConfiguracao cadastros)
    {
        return Origens(configuracao, ConhecimentoDosDados.Da(configuracao, cadastros));
    }

    private static IReadOnlyList<Origem> Origens(ConfiguracaoDeclarada configuracao, ConhecimentoDosDados conhecimento)
    {
        OrdemDoCronograma ordem = OrdemDoCronograma.Do(conhecimento.Cronograma);
        HashSet<string> citados = ReferenciasVivas.DadosCitados(configuracao).ToHashSet(StringComparer.Ordinal);
        IOrderedEnumerable<(string Dado, FaseConhecida Conhecida)> resolvidos = DerivadosDoSistema.DadosQueDependemDeData.Where(citados.Contains)
            .Select(dado => (Dado: dado, Conhecida: FaseEmQueODadoFicaConhecido.Resolver(conhecimento, ordem, dado)))
            .Where(static item => item.Conhecida.Recusa is null)
            .OrderBy(static item => item.Conhecida.Fase?.Ordem ?? int.MinValue);
        return [.. resolvidos.GroupBy(static item => item.Conhecida.Fase?.ReferenciaTemporalDosDados is null ? null : item.Conhecida.Fase)
            .Select(grupo => new Origem(grupo.Key, grupo.Key?.ReferenciaTemporalDosDados ?? configuracao.Coleta.ReferenciaTemporalDados,
                [.. grupo.Select(static item => item.Dado).Order(StringComparer.Ordinal)]))];
    }

    public sealed record DataDoDado(string Dado, DateOnly Data, Guid? FaseDeOrigemId);

    public static IReadOnlyList<DataDoDado> Resolver(ConfiguracaoDeclarada configuracao, CadastrosDaConfiguracao cadastros, TimeZoneInfo fusoHorario) =>
        [.. Origens(configuracao, cadastros)
            .SelectMany(origem => origem.Dados.Select(dado => new DataDoDado(dado,
                ReferenciaTemporalDosDados.DataDaReferencia(configuracao, origem.Referencia ?? throw new InvalidOperationException("A referência temporal não foi declarada."), fusoHorario)
                    ?? throw new InvalidOperationException("A referência temporal não foi resolvida."), origem.Fase?.Id)))
            .OrderBy(static item => item.Dado, StringComparer.Ordinal)];

    /// <summary>Resolve as datas disponíveis no rascunho, sem recusar referências ainda incompletas.</summary>
    public static IReadOnlyList<DataDoDado> ResolverEmMontagem(ConfiguracaoDeclarada configuracao, CatalogoDosDadosCitados catalogo, TimeZoneInfo fusoHorario) =>
        [.. Origens(configuracao, ConhecimentoDosDados.Da(configuracao, catalogo))
            .Where(static origem => origem.Referencia is not null)
            .SelectMany(origem => origem.Dados.Select(dado => (Dado: dado, Data: ReferenciaTemporalDosDados.DataDaReferencia(configuracao, origem.Referencia!, fusoHorario), Fase: origem.Fase)))
            .Where(static item => item.Data is not null)
            .Select(static item => new DataDoDado(item.Dado, item.Data!.Value, item.Fase?.Id))
            .OrderBy(static item => item.Dado, StringComparer.Ordinal)];

    internal static IReadOnlyList<FieldError> Conferir(ConfiguracaoDeclarada configuracao, CadastrosDaConfiguracao cadastros) =>
        [.. Origens(configuracao, cadastros).Select(origem => (Origem: origem, Erro: Recusa(configuracao, origem)))
            .Where(static item => item.Erro is not null)
            .Select(item => new FieldError(Campo(configuracao, item.Origem), item.Erro!))];

    private static string Campo(ConfiguracaoDeclarada configuracao, Origem origem) =>
        origem.Fase is null ? "coleta" : $"fases[{configuracao.Cronograma.CronogramaFases.ToList().FindIndex(fase => fase.Id == origem.Fase.Id)}].referenciaTemporalDosDados";

    private static DomainError? Recusa(ConfiguracaoDeclarada configuracao, Origem origem)
    {
        string dados = string.Join(", ", origem.Dados);
        ReferenciaTemporalDados? referencia = origem.Referencia;
        if (referencia is null)
            return Erro("Ausente", $"Configure a referência temporal dos dados: {dados}.");
        return RecusaDaReferencia(configuracao, referencia, dados);
    }

    private static DomainError? RecusaDaReferencia(ConfiguracaoDeclarada configuracao, ReferenciaTemporalDados referencia, string dados)
    {
        FaseCronograma? ancora = ReferenciaTemporalDosDados.FaseAncoraDaReferenciaTemporal(configuracao, referencia);
        if (referencia.Tipo is ReferenciaTipo.InicioFase or ReferenciaTipo.FimFase && ancora is null)
            return Erro("FaseInexistente", $"A fase de referência dos dados {dados} não pertence ao cronograma.");
        if (ancora is not null && (referencia.Tipo == ReferenciaTipo.InicioFase ? ancora.Inicio : ancora.Fim) is null)
            return Erro("ExtremoAusente", $"Defina o extremo da fase de referência dos dados: {dados}.");
        return referencia.Tipo == ReferenciaTipo.FimInscricao && !configuracao.Cronograma.CronogramaFases.Any(static f => f.ColetaInscricao && f.Fim is not null)
            ? Erro("FimInscricaoIndisponivel", $"Defina o fim da inscrição para os dados: {dados}.") : null;
    }

    private static DomainError Erro(string sufixo, string mensagem) => new($"ProcessoSeletivo.ReferenciaTemporalDados{sufixo}", mensagem);
}
