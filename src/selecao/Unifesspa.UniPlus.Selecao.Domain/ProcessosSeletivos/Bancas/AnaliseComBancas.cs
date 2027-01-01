namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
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
    /// <summary>O nome da fase da análise, como o edital o publicou.</summary>
    internal required string NomeDaFase { get; init; }

    /// <summary>O nome da etapa da análise, como o edital o publicou; nulo quando a análise é da própria fase.</summary>
    internal string? NomeDaEtapa { get; init; }

    /// <summary>O período da etapa da análise; a data que ela não declara vem da fase.</summary>
    internal required JanelaDeTempo PeriodoDoCronograma { get; init; }

    /// <summary>Se a fase da análise é organizada em chamadas.</summary>
    internal bool FaseOrganizadaEmChamadas { get; init; }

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

    /// <summary>Se as modalidades que a análise declara cobrem todas as que o processo oferta.</summary>
    internal bool AtendeTodas(IReadOnlyList<string> oferecidas) => Bancas[0].Modalidades.AtendeTodas(oferecidas);

    /// <summary>Se a banca, do edital ou cadastrada pela unidade, faz esta análise.</summary>
    internal bool TemABanca(Guid bancaId) => Bancas.Any(banca => banca.Id == bancaId);

    /// <summary>A banca do edital ao lado da qual a unidade cadastrou a informada, que repete a chave dela; nula na banca do edital.</summary>
    internal Guid? OrigemDa(BancaDaAnalise informada) =>
        informada.Chave is { } chave && Bancas.First(banca => banca.Chave == chave).Id is var declarada && declarada != informada.Id ? declarada : null;

    /// <summary>A recusa de cadastrar outra banca na análise; vazia quando ela aceita.</summary>
    /// <param name="estaEncerrada">Se a unidade encerrou a banca dada.</param>
    internal IReadOnlyList<FieldError> RecusasDeOutraBanca(Func<Guid, bool> estaEncerrada)
    {
        DomainError? motivo = Tipo switch
        {
            { Papel: PapelDaBanca.ImportaAsNotasDoInep } => CadastroDaBancaErrors.AnaliseNaoAceitaOutraBanca(),
            { JulgaASegundaInstancia: true } when Bancas.Any(banca => !estaEncerrada(banca.Id)) =>
                CadastroDaBancaErrors.SegundaInstanciaTemUmaSoBanca(),
            _ => null,
        };
        return motivo is null ? [] : [new(null, motivo)];
    }

    /// <summary>A recusa de informar os parâmetros da entrevista; vazia quando alguma banca da análise recebe as pessoas em sessão.</summary>
    internal IReadOnlyList<FieldError> RecusasDosParametrosDaEntrevista() =>
        Bancas.Any(static banca => banca.TemSessao) ? [] : [new(null, CadastroDaBancaErrors.AnaliseSemEntrevista())];

    /// <summary>
    /// Se a fase ou etapa desta análise tem uma só banca aberta do tipo, e a cópia do tipo nessa banca pede duas ou mais. É só aviso: a
    /// unidade trabalha com uma banca se quiser.
    /// </summary>
    /// <param name="daFase">Todas as análises da fase e das etapas dela.</param>
    /// <param name="estaEncerrada">Se a unidade encerrou a banca dada.</param>
    internal bool FaltaSegundaBanca(IEnumerable<AnaliseComBancas> daFase, Func<Guid, bool> estaEncerrada) =>
        daFase.Where(outra => outra.EtapaId == EtapaId && outra.Tipo.Codigo == Tipo.Codigo)
            .SelectMany(static outra => outra.Bancas)
            .Where(banca => !estaEncerrada(banca.Id))
            .ToArray() is [{ Tipo.ExigeDuasOuMaisBancas: true }];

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
                .SelectMany(etapa => DoLugar(fase, etapa, DaEtapa(etapa, configuracao.Avaliacao.ConferenciasDasBancas))),
        ];
    }

    /// <summary>Reúne as bancas de um lugar, que é a fase ou uma etapa dela, pelas análises que fazem.</summary>
    /// <param name="fase">A fase em que as bancas atuam.</param>
    /// <param name="etapa">A etapa em que as bancas atuam; nula quando atuam na própria fase.</param>
    /// <param name="bancas">As bancas do lugar, na ordem do edital.</param>
    internal static IReadOnlyList<AnaliseComBancas> DoLugar(FaseCronograma fase, EtapaProcesso? etapa, IReadOnlyList<BancaDaAnalise> bancas)
    {
        ArgumentNullException.ThrowIfNull(fase);
        ArgumentNullException.ThrowIfNull(bancas);

        return [.. GrupoDeCandidatosAtendidos.Agrupar([.. bancas.Select(static banca => (banca.Tipo.Codigo, banca.Categorias))])
            .Select(grupo => grupo.Posicoes.Select(posicao => bancas[posicao]).ToArray())
            .SelectMany(static doGrupo => doGrupo.GroupBy(banca => doGrupo.First(banca.FazAMesmaAnaliseQue)))
            .Select(analise => new AnaliseComBancas(
                etapa?.Id, [.. analise], fase.OrganizadaEmChamadas && analise.Key.Tipo.RecebeConvocados)
            {
                NomeDaFase = fase.TipoFaseNome,
                NomeDaEtapa = etapa?.Nome,
                PeriodoDoCronograma = new(etapa?.Inicio ?? fase.Inicio, etapa?.Fim ?? fase.Fim),
                FaseOrganizadaEmChamadas = fase.OrganizadaEmChamadas,
            })];
    }

    private static BancaDaAnalise[] DaFase(FaseCronograma fase, ConferenciasDasBancasPorChave conferencias) =>
        [.. fase.BancasRequeridas.Select(banca =>
            new BancaDaAnalise(banca.Id, banca.Tipo, banca.ChaveDosCandidatosAtendidos(), conferencias.FiltroDaBanca(banca.Chave),
                ComposicaoDeclarada.De(banca.Tipo.Papel, banca.RegraDeDeliberacao))
            {
                Chave = banca.Chave,
                ItensDoEdital = conferencias.Buscar(banca.Chave)?.Itens ?? [],
                Sessao = banca.Sessao,
                RegraDeDeliberacao = banca.RegraDeDeliberacao,
                ConsequenciaDaAusencia = banca.ConsequenciaDaAusencia,
                ImpedeQuemAvaliouDeJulgarORecurso = banca.ImpedeQuemAvaliouDeJulgarORecurso,
            })];

    private static BancaDaAnalise[] DaEtapa(EtapaProcesso etapa, ConferenciasDasBancasPorChave conferencias) =>
        [.. etapa.Bancas.Select(banca => new BancaDaAnalise(banca.Id, banca.Tipo, [], conferencias.FiltroDaBanca(banca.Chave),
            ComposicaoDeclarada.De(banca.Tipo.Papel, banca.RegraDeDeliberacao))
        {
            Chave = banca.Chave,
            ItensDoEdital = conferencias.Buscar(banca.Chave)?.Itens ?? [],
            Sessao = banca.Sessao,
            RegraDeDeliberacao = banca.RegraDeDeliberacao,
            ConsequenciaDaAusencia = banca.ConsequenciaDaAusencia,
            ImpedeQuemAvaliouDeJulgarORecurso = banca.ImpedeQuemAvaliouDeJulgarORecurso,
        })];
}
