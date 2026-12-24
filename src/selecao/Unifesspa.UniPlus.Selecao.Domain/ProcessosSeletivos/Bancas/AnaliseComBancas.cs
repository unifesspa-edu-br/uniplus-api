namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Ordenacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// As bancas que fazem a mesma análise: estão na mesma fase ou etapa, são do mesmo tipo e atendem as mesmas categorias de
/// documento e as mesmas modalidades. Cada pessoa vai a uma só delas.
/// </summary>
/// <param name="EtapaId">A etapa em que a análise acontece; nula quando ela acontece na própria fase.</param>
/// <param name="Bancas">Uma ou mais bancas: as do edital, na ordem dele, e depois as que a unidade cadastrou, na ordem do cadastro.</param>
/// <param name="AceitaFormaDeEncaminhamento">Se a unidade define como as pessoas são distribuídas entre as bancas: só na fase organizada em chamadas e quando as bancas recebem convocados.</param>
internal sealed record AnaliseComBancas(Guid? EtapaId, IReadOnlyList<BancaDaAnalise> Bancas, bool AceitaFormaDeEncaminhamento)
{
    /// <summary>
    /// A primeira banca que o edital declara identifica a análise. A retificação que muda as modalidades mantém essa banca; a que
    /// a retira faz a seguinte identificar a análise, ainda sem modo definido.
    /// </summary>
    internal Guid PrimeiraBancaId => Bancas[0].Id;

    /// <summary>O tipo das bancas, como a primeira delas o copiou do cadastro.</summary>
    internal TipoDeBancaCopiado Tipo => Bancas[0].Tipo;

    /// <summary>Os códigos das categorias de documento que as bancas atendem; vazio quando atendem todos os candidatos.</summary>
    internal IReadOnlyList<string> Categorias => Bancas[0].Categorias;

    /// <summary>Os códigos das modalidades da convocação que as bancas atendem; vazio quando não foram declaradas.</summary>
    internal IReadOnlyList<string> Modalidades => Bancas[0].Modalidades.Codigos;

    /// <summary>Se a análise atende a modalidade; todas as bancas dela atendem as mesmas.</summary>
    internal bool Atende(string modalidade) => Bancas[0].Modalidades.Atende(modalidade);

    /// <summary>Todas as recusas de definir a forma dada para a análise, na ordem em que se conferem; vazia quando a definição é possível.</summary>
    /// <param name="forma">A forma pedida; nula quando não foi informada ou não existe.</param>
    internal IReadOnlyList<FieldError> RecusasDaDefinicao(FormaDeEncaminhamento? forma)
    {
        List<FieldError> recusas = [];
        if (!AceitaFormaDeEncaminhamento)
        {
            recusas.Add(new(null, new DomainError(FormaDeEncaminhamentoErrorCodes.NaoSeAplica,
                "Só as análises que recebem pessoas convocadas em chamada têm modo de distribuição das pessoas.")));
        }

        if (forma is not { } informada || !Enum.IsDefined(informada))
        {
            recusas.Add(new("formaDeEncaminhamento", new DomainError(FormaDeEncaminhamentoErrorCodes.Invalida, "Escolha o modo automático ou o manual.")));
        }

        return recusas;
    }

    /// <summary>As análises da fase e, em seguida, as de cada etapa dela, na ordem das etapas.</summary>
    internal static IReadOnlyList<AnaliseComBancas> Da(FaseCronograma fase, ConfiguracaoPublicada configuracao)
    {
        ArgumentNullException.ThrowIfNull(fase);
        ArgumentNullException.ThrowIfNull(configuracao);
        IEnumerable<EtapaProcesso> etapas = configuracao.Avaliacao.Etapas
            .Where(etapa => string.Equals(etapa.FaseCodigo, fase.Codigo, StringComparison.Ordinal));

        return
        [
            .. DoLugar(fase, null, DaFase(fase, configuracao.Cronograma.ConferenciasDasBancas)),
            .. OrdemDaConfiguracao.Etapas(etapas)
                .SelectMany(etapa => DoLugar(fase, etapa.Id, DaEtapa(etapa, configuracao.Avaliacao.ConferenciasDasBancas))),
        ];
    }

    /// <summary>Reúne as bancas de um lugar, que é a fase ou uma etapa dela, pelas análises que fazem.</summary>
    /// <param name="fase">A fase em que as bancas atuam.</param>
    /// <param name="etapaId">A etapa em que as bancas atuam; nula quando atuam na própria fase.</param>
    /// <param name="bancas">As bancas do lugar, na ordem do edital.</param>
    internal static IReadOnlyList<AnaliseComBancas> DoLugar(FaseCronograma fase, Guid? etapaId, IReadOnlyList<BancaDaAnalise> bancas)
    {
        ArgumentNullException.ThrowIfNull(fase);
        ArgumentNullException.ThrowIfNull(bancas);

        return [.. GrupoDeCandidatosAtendidos.Agrupar([.. bancas.Select(static banca => (banca.Tipo.Codigo, banca.Categorias))])
            .Select(grupo => grupo.Posicoes.Select(posicao => bancas[posicao]).ToArray())
            .SelectMany(static doGrupo => doGrupo.GroupBy(banca => doGrupo.First(banca.FazAMesmaAnaliseQue)))
            .Select(analise => new AnaliseComBancas(
                etapaId, [.. analise], fase.OrganizadaEmChamadas && analise.Key.Tipo.RecebeConvocados))];
    }

    private static BancaDaAnalise[] DaFase(FaseCronograma fase, ConferenciasDasBancasPorChave conferencias) =>
        [.. fase.BancasRequeridas.Select(banca =>
            new BancaDaAnalise(banca.Id, banca.Tipo, banca.ChaveDosCandidatosAtendidos(), conferencias.FiltroDaBanca(banca.Chave),
                ComposicaoDeclarada.De(banca.Tipo.Papel, banca.RegraDeDeliberacao))
            { Chave = banca.Chave })];

    private static BancaDaAnalise[] DaEtapa(EtapaProcesso etapa, ConferenciasDasBancasPorChave conferencias) =>
        [.. etapa.Bancas.Select(banca => new BancaDaAnalise(banca.Id, banca.Tipo, [], conferencias.FiltroDaBanca(banca.Chave),
            ComposicaoDeclarada.De(banca.Tipo.Papel, banca.RegraDeDeliberacao))
        { Chave = banca.Chave })];
}
