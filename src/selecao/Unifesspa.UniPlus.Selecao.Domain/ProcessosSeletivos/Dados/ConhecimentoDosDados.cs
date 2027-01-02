namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ImportacaoDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A pergunta que decide se uma regra é válida: o dado que ela cita é conhecido no ponto onde ela
/// é usada? (UNI-REQ-0144, UNI-REQ-0077.) O dado é conhecido quando (1) o produtor é o formulário do
/// ponto ou um que ele alcança, (2) a fase do catálogo é igual ou anterior à vez do envio do ponto
/// (<see cref="NoPonto"/>, regra de formulário) ou à fase da exigência na ordem do cronograma
/// (<see cref="NaExigencia"/>, regra de aplicação e de repetição da exigência de documento) e (3) o
/// derivado tem todas as dependências conhecidas pelas mesmas condições; o ciclo não é conhecido. O dado
/// que nenhum formulário produz e o catálogo situa numa fase é resolvido pelo sistema nela. O dado que um
/// relatório da importação traz em toda linha, inteiro quando é parte de dado básico, é resposta anterior a
/// todos os formulários, e o dado "veio na importação" do dado básico é conhecido quando algum relatório
/// declara o dado inteiro, mesmo em coluna opcional, que pode vir preenchida.
/// </summary>
public sealed record ConhecimentoDosDados(
    IReadOnlyList<ColetaDoFormulario> Coletas,
    CatalogoDosDadosCitados Catalogo,
    IReadOnlyCollection<FaseCronograma> Cronograma) : IOrigensDoDado
{
    /// <summary>
    /// O conhecimento dos dados da configuração: as coletas dos formulários na ordem que a publicação usa, o catálogo com as
    /// dependências que as regras de derivação do processo acrescentam às dos derivados do catálogo, e o cronograma. É o ponto
    /// de uso único das conferências que julgam o que uma regra cita.
    /// </summary>
    public static ConhecimentoDosDados Da(ConfiguracaoDeclarada configuracao, CatalogoDosDadosCitados catalogo)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(catalogo);

        return new(ColetaDoFormulario.DosFormularios(configuracao), catalogo.ComAsDerivacoesDoProcesso(configuracao.DerivacoesEfetivas()), configuracao.Cronograma.CronogramaFases) { Origem = configuracao.Origem, NumeroDeOpcoesDeCurso = configuracao.Vagas.OpcoesDeCurso.Numero };
    }

    /// <summary>O conhecimento da configuração com o que as versões publicadas coletaram, como a publicação e o painel o usam.</summary>
    public static ConhecimentoDosDados Da(ConfiguracaoDeclarada configuracao, CadastrosDaConfiguracao cadastros)
    {
        ArgumentNullException.ThrowIfNull(cadastros);

        return Da(configuracao, cadastros.CatalogoDosDados) with { Publicadas = cadastros.Historico };
    }

    public int? NumeroDeOpcoesDeCurso { get; init; }

    /// <summary>Os relatórios da importação do resultado; vazio até existir o catálogo de leiautes: o dado que só o arquivo importado traz fica fora do processo.</summary>
    public RelatoriosConsiderados Relatorios { get; init; } = RelatoriosConsiderados.Nenhum;

    /// <summary>Onde cada parte da configuração está no documento recebido; a identidade quando a configuração vem da raiz.</summary>
    public OrigemNoDocumento Origem { get; init; } = OrigemNoDocumento.Identidade;

    /// <summary>A leitura das versões publicadas, inclusive a falha que impede conferir as respostas.</summary>
    public HistoricoDasVersoesPublicadas Publicadas { get; init; } = HistoricoDasVersoesPublicadas.AntesDaPrimeiraPublicacao;

    /// <summary>Se o dado é conhecido no ponto, para a regra de formulário: a fase do catálogo vale pela vez do envio.</summary>
    public ConhecimentoDoDadoNoPonto NoPonto(string dado, PontoDeUso ponto)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dado);
        ArgumentNullException.ThrowIfNull(ponto);
        return Conhecimento(dado, [], d => DaOrigem(d, ponto), d => FaseDoCatalogoNoEnvio(d, ponto));
    }

    internal ConhecimentoDoDadoNoPonto NoPontoParaGravacao(string dado, PontoDeUso ponto) =>
        Conhecimento(dado, [], d => DaOrigem(d, ponto), d => FaseParaGravacao(d, ponto));

    private ConhecimentoDoDadoNoPonto FaseParaGravacao(string dado, PontoDeUso ponto)
    {
        ConhecimentoDoDadoNoPonto fase = FaseDoCatalogoNoEnvio(dado, ponto);
        return fase == ConhecimentoDoDadoNoPonto.FaseDoCatalogoForaDoCronograma ? ConhecimentoDoDadoNoPonto.Conhecido : fase;
    }

    /// <summary>Se o dado é conhecido no formulário cuja fase ainda não pode ser conferida.</summary>
    public ConhecimentoDoDadoNoPonto NoFormularioSemFase(string dado, FormularioDeclarado formulario)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dado);
        ArgumentNullException.ThrowIfNull(formulario);
        return Conhecimento(dado, [], d => OrigemSemFase(d, formulario), static _ => ConhecimentoDoDadoNoPonto.Conhecido);
    }

    /// <summary>
    /// Se o dado é conhecido no formulário que entrega a exigência de documento, na ordem das recusas: a origem e o alcance das
    /// respostas, a fase em que o dado fica conhecido, que não pode ser posterior à da exigência na ordem do cronograma
    /// (<see cref="FaseEmQueODadoFicaConhecido"/>), e as dependências do derivado.
    /// </summary>
    public ConhecimentoNaExigencia NaExigencia(string dado, PontoDeUso ponto)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dado);
        ArgumentNullException.ThrowIfNull(ponto);

        ConhecimentoDoDadoNoPonto daOrigem = DaOrigem(dado, ponto);
        if (daOrigem != ConhecimentoDoDadoNoPonto.Conhecido)
        {
            return new(daOrigem, null);
        }

        return RecusaDaFaseNaExigencia(dado, ponto) is { } daFase
            ? new(ConhecimentoDoDadoNoPonto.Conhecido, daFase)
            : new(DasDependenciasNaExigencia(dado, ponto), null);
    }

    /// <summary>
    /// O primeiro dado coletado por outro formulário que as versões publicadas não garantem, entre o dado citado e
    /// as dependências dele (UNI-REQ-0144): quem preencheu aquele formulário numa versão anterior pode não o ter
    /// informado. O dado coletado encerra a busca, e o que nenhum formulário produz vale pelas dependências.
    /// </summary>
    /// <param name="dado">O dado citado.</param>
    /// <param name="formularioDeQuemCita">O formulário de quem cita, cujos dados seguem a versão dele; nulo quando quem cita não é formulário.</param>
    public (string Dado, CodigoDoFormulario Produtor)? NaoGarantidoNasVersoesPublicadas(string dado, CodigoDoFormulario? formularioDeQuemCita)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dado);

        return NaoGarantido(Publicadas, dado, formularioDeQuemCita, []);
    }

    IReadOnlyCollection<FaseCronograma> IOrigensDoDado.Cronograma => Cronograma;

    string? IOrigensDoDado.CodigoDaFaseDoCatalogo(string dado) => CodigoDaFaseDoCatalogo(dado);

    IEnumerable<FaseCronograma> IOrigensDoDado.FasesDosFormulariosQueColetam(string dado) =>
        Coletas.Where(coleta => coleta.Produz(dado))
            .SelectMany(coleta => Cronograma.Where(fase => fase.Id == coleta.Formulario.FaseId));

    IEnumerable<string> IOrigensDoDado.Dependencias(string dado) =>
        Catalogo.DependenciasDosDerivados.GetValueOrDefault(dado) ?? [];

    /// <summary>
    /// O código do grupo repetível de que o dado é campo, em qualquer formulário, ou nulo. Sem formulário que o produza, vale o grupo em
    /// que o documento o enviou, mesmo que a leitura não o tenha adotado.
    /// </summary>
    public string? GrupoDoCampo(string dado) =>
        AlgumFormularioProduz(dado)
            ? Coletas.Select(coleta => coleta.GrupoDoCampo(dado)).FirstOrDefault(static grupo => grupo is not null)
            : Origem.GrupoDoDadoEnviadoSemAdocao(dado);

    /// <summary>
    /// Se o dado, ou algum de que o cálculo dele depende, só está em parte do documento que a leitura não adotou: a regra que o cita não
    /// foi conferida, e o item do painel não pode aparecer cumprido.
    /// </summary>
    internal bool DependeDeDadoNaoLido(string dado) => DependeDeDadoNaoLido(dado, []);

    private bool DependeDeDadoNaoLido(string dado, HashSet<string> vistos) =>
        vistos.Add(dado) && !AlgumFormularioProduz(dado)
        && (Origem.DadoEnviadoSemAdocao(dado)
            || (Catalogo.DependenciasDosDerivados.GetValueOrDefault(dado) ?? []).Any(dependencia => DependeDeDadoNaoLido(dependencia, vistos)));

    private bool AlgumFormularioProduz(string dado) => Coletas.Any(coleta => coleta.Produz(dado));

    /// <summary>
    /// O ponto de uso da exigência de documento: o formulário que a entrega, na fase dela. Nulo quando o
    /// processo não tem o formulário na fase da exigência, que é recusa da conferência das exigências.
    /// </summary>
    public PontoDeUso? PontoDaExigencia(CodigoDoFormulario codigoDoFormulario, Guid faseDaExigenciaId) =>
        Coletas.Select(static coleta => coleta.Formulario).FirstOrDefault(formulario => formulario.Codigo == codigoDoFormulario && formulario.FaseId == faseDaExigenciaId) is { } formularioDaExigencia
        && Cronograma.FirstOrDefault(fase => fase.Id == faseDaExigenciaId) is { } faseDaExigencia
            ? new PontoDeUso(faseDaExigencia, formularioDaExigencia)
            : null;

    /// <summary>
    /// Os dados que os formulários alcançados pelo ponto produzem e que são conhecidos nele, sem os do
    /// próprio formulário do ponto: o que as regras dele podem citar além dos campos dele.
    /// </summary>
    public IReadOnlySet<string> ConhecidosAntesDoFormulario(PontoDeUso ponto)
    {
        ArgumentNullException.ThrowIfNull(ponto);
        return ConhecidosAntes(ponto.Formulario?.Codigo, formulario => AlcanceDasRespostas.Alcanca(ponto, formulario, Cronograma),
            dado => NoPonto(dado, ponto));
    }

    /// <summary>Os dados de outros formulários obrigatórios e da importação conhecidos sem conferir a fase.</summary>
    public IReadOnlySet<string> ConhecidosAntesDoFormularioSemFase(FormularioDeclarado formulario)
    {
        ArgumentNullException.ThrowIfNull(formulario);
        return ConhecidosAntes(formulario.Codigo, static outro => outro.Obrigatorio, dado => NoFormularioSemFase(dado, formulario));
    }

    private HashSet<string> ConhecidosAntes(CodigoDoFormulario? codigo, Func<FormularioDeclarado, bool> alcanca,
        Func<string, ConhecimentoDoDadoNoPonto> conhecimento) => Coletas
        .Where(coleta => coleta.Formulario.Codigo != codigo && alcanca(coleta.Formulario))
        .SelectMany(static coleta => coleta.DadosProduzidos).Concat(DadosDaImportacao)
        .Where(dado => conhecimento(dado) == ConhecimentoDoDadoNoPonto.Conhecido).ToHashSet(StringComparer.Ordinal);

    /// <summary>Os dados que os relatórios trazem em toda linha e os dados de presença dos dados que eles trazem inteiros.</summary>
    private IEnumerable<string> DadosDaImportacao =>
        Relatorios.Considerados.SelectMany(static leiaute => leiaute.Dados)
            .Where(static dado => dado.Presenca == PresencaDoDadoNoArquivo.EmTodaLinha)
            .Select(static dado => dado.DadoCodigo)
            .Concat(Catalogo.PresencasNaImportacao.Select(static presenca => presenca.Dado));

    /// <summary>As dependências dos dados calculados pelo processo e pelo sistema.</summary>
    public static Dictionary<string, IReadOnlyCollection<string>> MapaDeDerivacoes(
        IEnumerable<ConfiguracaoDerivacaoDado> derivacoes, IReadOnlyDictionary<string, IReadOnlyCollection<string>>? dependencias = null)
    {
        ArgumentNullException.ThrowIfNull(derivacoes);
        CatalogoDosDadosCitados catalogo = CatalogoDosDadosCitados.Vazio with
        { DependenciasDosDerivados = dependencias ?? CatalogoDosDadosCitados.Vazio.DependenciasDosDerivados };
        return DerivadosDoSistema.ComAsDoSistema(catalogo.ComAsDerivacoesDoProcesso(derivacoes).DependenciasDosDerivados);
    }

    private ConhecimentoDoDadoNoPonto Conhecimento(
        string dado, HashSet<string> emAvaliacao, Func<string, ConhecimentoDoDadoNoPonto> daOrigem, Func<string, ConhecimentoDoDadoNoPonto> daFase)
    {
        ConhecimentoDoDadoNoPonto origem = daOrigem(dado);
        if (origem != ConhecimentoDoDadoNoPonto.Conhecido)
        {
            return origem;
        }

        ConhecimentoDoDadoNoPonto fase = daFase(dado);
        return fase == ConhecimentoDoDadoNoPonto.Conhecido && Catalogo.DependenciasDosDerivados.ContainsKey(dado)
            ? DependenciasNoPonto(dado, emAvaliacao, daOrigem, daFase)
            : fase;
    }

    /// <summary>A recusa de a fase em que o dado fica conhecido ser posterior à da exigência, antes de qualquer outra situação; nula quando não é.</summary>
    public DomainError? RecusaDaFaseNaExigencia(string dado, PontoDeUso ponto)
    {
        ArgumentNullException.ThrowIfNull(ponto);
        OrdemDoCronograma ordem = OrdemDoCronograma.Do(Cronograma);

        return FaseEmQueODadoFicaConhecido.RecusaDeFasePosterior(dado, FaseEmQueODadoFicaConhecido.Resolver(this, ordem, dado), ponto.Fase, ordem);
    }

    // A fase do catálogo já foi julgada pela ordem do cronograma: aqui só contam a origem e o alcance das dependências.
    private ConhecimentoDoDadoNoPonto DasDependenciasNaExigencia(string dado, PontoDeUso ponto) =>
        Catalogo.DependenciasDosDerivados.ContainsKey(dado)
            ? DependenciasNoPonto(dado, [], d => DaOrigem(d, ponto), static _ => ConhecimentoDoDadoNoPonto.Conhecido)
            : ConhecimentoDoDadoNoPonto.Conhecido;

    /// <summary>
    /// O formulário que produz o dado é o do ponto ou um que ele alcança. Sem formulário produtor, o dado vale
    /// pela importação, quando um relatório o traz, ou pelo catálogo: o declarado não existe no processo, e o
    /// derivado ou o resolvido pelo sistema vale pelo catálogo.
    /// </summary>
    private ConhecimentoDoDadoNoPonto DaOrigem(string dado, PontoDeUso ponto) =>
        DaOrigem(dado, formulario => AlcanceDasRespostas.Alcanca(ponto, formulario, Cronograma));

    private ConhecimentoDoDadoNoPonto OrigemSemFase(string dado, FormularioDeclarado formulario) =>
        DaOrigem(dado, produtor => produtor.Codigo == formulario.Codigo || produtor.Obrigatorio);

    private ConhecimentoDoDadoNoPonto DaOrigem(string dado, Func<FormularioDeclarado, bool> alcanca)
    {
        ColetaDoFormulario[] produtores = [.. Coletas.Where(coleta => coleta.Produz(dado))];
        if (produtores.Length == 0) return SemFormularioProdutor(dado);
        return produtores.Any(produtor => alcanca(produtor.Formulario))
            ? ConhecimentoDoDadoNoPonto.Conhecido : ConhecimentoDoDadoNoPonto.RespostaNaoAlcancada;
    }

    // O dado enviado em parte que a leitura não adotou não é acusado de faltar no processo: a causa é a da parte ou a da fase.
    private ConhecimentoDoDadoNoPonto SemFormularioProdutor(string dado)
    {
        ConhecimentoDoDadoNoPonto situacao = DaImportacao(dado) ?? DoCatalogo(dado);
        return situacao == ConhecimentoDoDadoNoPonto.ForaDoProcesso && Origem.DadoEnviadoSemAdocao(dado)
            ? ConhecimentoDoDadoNoPonto.Conhecido
            : situacao;
    }

    private (string Dado, CodigoDoFormulario Produtor)? NaoGarantido(
        HistoricoDasVersoesPublicadas publicadas, string dado, CodigoDoFormulario? formularioDeQuemCita, HashSet<string> emAvaliacao)
    {
        CodigoDoFormulario[] produtores = [.. Coletas.Where(coleta => coleta.Produz(dado)).Select(static coleta => coleta.Formulario.Codigo)];
        if (produtores.Length > 0)
        {
            return produtores.Any(produtor => produtor == formularioDeQuemCita || publicadas.Garante(produtor, dado)) ? null : (dado, produtores[0]);
        }

        return emAvaliacao.Add(dado)
            ? (Catalogo.DependenciasDosDerivados.GetValueOrDefault(dado) ?? [])
                .Select(dependencia => NaoGarantido(publicadas, dependencia, formularioDeQuemCita, emAvaliacao))
                .FirstOrDefault(static naoGarantido => naoGarantido is not null)
            : null;
    }

    private ConhecimentoDoDadoNoPonto? DaImportacao(string dado)
    {
        if (Catalogo.PresencasNaImportacao.FirstOrDefault(presenca => string.Equals(presenca.Dado, dado, StringComparison.Ordinal)) is { } presenca)
        {
            return Relatorios.DeclaramTodosEmAlgum(presenca.DadosDoDadoBasico) ? ConhecimentoDoDadoNoPonto.Conhecido : ConhecimentoDoDadoNoPonto.ForaDoProcesso;
        }

        IReadOnlySet<string>? dadoBasico = Catalogo.PresencasNaImportacao.FirstOrDefault(presenca => presenca.DadosDoDadoBasico.Contains(dado))?.DadosDoDadoBasico;
        bool trazido = dadoBasico is null ? Relatorios.Traz(dado) : Relatorios.TrazTodosEmAlgum(dadoBasico);
        return trazido ? ConhecimentoDoDadoNoPonto.Conhecido : null;
    }

    private ConhecimentoDoDadoNoPonto DoCatalogo(string dado)
    {
        bool situadoNoCatalogo = Catalogo.FaseDoCatalogoPorDado.ContainsKey(dado) || Catalogo.DependenciasDosDerivados.ContainsKey(dado);
        return situadoNoCatalogo && !(NumeroDeOpcoesDeCurso == 1 && DerivadosDoSistema.CalculadosPorOpcaoDeCurso.Contains(dado))
            && !Catalogo.ProcessoNaoCalcula(dado) && !Catalogo.DadosDeclarados.Contains(dado)
            ? ConhecimentoDoDadoNoPonto.Conhecido
            : ConhecimentoDoDadoNoPonto.ForaDoProcesso;
    }

    private string? CodigoDaFaseDoCatalogo(string dado) =>
        Catalogo.FaseDoCatalogoPorDado.GetValueOrDefault(dado) is { } codigo && !FaseDoCatalogoPodeSerARecusada(dado, codigo) ? codigo : null;

    // A fase que falta no cronograma pode ser a que a leitura recusou: o dado não lido não é acusado de estar fora do cronograma.
    private bool FaseDoCatalogoPodeSerARecusada(string dado, string codigo) =>
        Origem.TemParteRecusadaEm(CronogramaDoProcesso.ListaDasFases)
        && FaseEmQueODadoFicaConhecido.FaseDoPontoDeResolucao(codigo, Cronograma) is null
        && DependeDeDadoNaoLido(dado);

    private ConhecimentoDoDadoNoPonto FaseDoCatalogoNoEnvio(string dado, PontoDeUso ponto)
    {
        if (CodigoDaFaseDoCatalogo(dado) is not { } codigoDaFase)
        {
            return ConhecimentoDoDadoNoPonto.Conhecido;
        }

        FaseCronograma? faseDoCatalogo = FaseEmQueODadoFicaConhecido.FaseDoPontoDeResolucao(codigoDaFase, Cronograma);
        if (faseDoCatalogo is null)
        {
            return ConhecimentoDoDadoNoPonto.FaseDoCatalogoForaDoCronograma;
        }

        return MomentoDoEnvio.Da(faseDoCatalogo, Cronograma) <= MomentoDoEnvio.Da(ponto.Fase, Cronograma)
            ? ConhecimentoDoDadoNoPonto.Conhecido
            : ConhecimentoDoDadoNoPonto.ConhecidoEmFasePosterior;
    }

    private ConhecimentoDoDadoNoPonto DependenciasNoPonto(
        string dado, HashSet<string> emAvaliacao, Func<string, ConhecimentoDoDadoNoPonto> daOrigem, Func<string, ConhecimentoDoDadoNoPonto> daFase)
    {
        if (!emAvaliacao.Add(dado))
        {
            return ConhecimentoDoDadoNoPonto.DependenciaDesconhecida;
        }

        ConhecimentoDoDadoNoPonto[] situacoes = [.. Catalogo.DependenciasDosDerivados[dado]
            .Select(dependencia => Conhecimento(dependencia, emAvaliacao, daOrigem, daFase))];
        emAvaliacao.Remove(dado);
        return SituacaoDoDadoCalculado(situacoes);
    }

    private static ConhecimentoDoDadoNoPonto SituacaoDoDadoCalculado(IReadOnlyList<ConhecimentoDoDadoNoPonto> situacoes)
    {
        if (situacoes.All(static situacao => situacao == ConhecimentoDoDadoNoPonto.Conhecido))
            return ConhecimentoDoDadoNoPonto.Conhecido;
        return situacoes.All(static situacao => situacao is ConhecimentoDoDadoNoPonto.Conhecido or ConhecimentoDoDadoNoPonto.ConhecidoEmFasePosterior)
            ? ConhecimentoDoDadoNoPonto.ConhecidoEmFasePosterior
            : ConhecimentoDoDadoNoPonto.DependenciaDesconhecida;
    }
}
