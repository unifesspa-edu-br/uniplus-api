namespace Unifesspa.UniPlus.Testes.Compartilhado;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Testes.Compartilhado.AjustesDoFormularioDeTeste;

/// <summary>
/// O formulário mínimo de um papel para os testes que não tratam da estrutura dele: uma seção
/// de dados e a revisão e aceite, na fase do cronograma que o papel pede, quando o processo a
/// tem. Os itens sem seção vão para a seção de dados. O de inscrição tem antes a seção reservada
/// com o conjunto básico do candidato, como a escrita o monta: os itens do teste sobem acima dela
/// quando colidem, e o básico que o teste declara vai para a seção, na ordem dele, sem se repetir.
/// </summary>
internal static class FormularioDeTeste
{
    public static FormularioProcesso DaInscricao(ProcessoSeletivo processo) =>
        processo.Formularios.Single(f => f.Codigo.Valor != HomologacaoDasInscricoesDeTeste.FormularioDoRecurso);

    private static PosicoesEnviadas PosicoesDasPaginas(IEnumerable<PaginaDoFormulario> paginas) =>
        PosicoesEnviadas.DasPaginasEnviadas([.. paginas.Select(static (pagina, indice) => new OcorrenciaEnviada(pagina.Codigo, pagina.Ordem, indice))], PaginasNaoMontadas.Nenhuma);

    internal static PosicoesEnviadas PosicoesDosTermos(IEnumerable<TermoExigidoFormulario> termos) =>
        PosicoesEnviadas.DosTermosEnviados([.. termos.Select(static termo => termo.Declarado)]);

    public const string Secao = "DADOS";

    public static CatalogoDosDadosCitados CatalogoDeTeste { get; } = new(
        new Dictionary<string, string> { ["FAIXA_ETARIA"] = "INSCRICAO", ["IDADE_NA_DATA_DO_ENVIO"] = "INSCRICAO" }, [], DerivadosDoSistema.ComAsDoSistema([]))
    { DadosCalculados = ["FAIXA_ETARIA", "IDADE_NA_DATA_DO_ENVIO"], DadosQueExigemCalculo = ["FAIXA_ETARIA", "IDADE_NA_DATA_DO_ENVIO"] };

    public static PosicoesEnviadas PosicoesDosItens(IReadOnlyList<DadoColetado> dados, IReadOnlyList<GrupoColetado>? grupos) =>
        PosicoesEnviadas.DasOcorrencias([.. dados.Select(static (d, i) => new OcorrenciaEnviada(d.DadoCodigo, d.Ordem, i))], [.. (grupos ?? []).Select(static (g, i) => new OcorrenciaEnviada(g.Codigo, g.Ordem, i))],
            [.. (grupos ?? []).Select(static g => (IReadOnlyList<OcorrenciaEnviada>)[.. g.Subitens.Select(static (item, i) => new OcorrenciaEnviada(item.DadoCodigo, item.Ordem, i))])]);

    public static Result DefinirFormulario(this ProcessoSeletivo processo, FormularioDeclarado declarado, string? titulo,
        IReadOnlyList<PaginaDoFormulario> paginas, IReadOnlyList<DadoColetado>? itensDaCriacao,
        RegrasDeEnvioDoFormulario envio, CatalogoDosDadosCitados catalogo) =>
        processo.DefinirFormulario(declarado, titulo, paginas, itensDaCriacao, envio, catalogo, PosicoesDasPaginas(paginas));

    public static Result DefinirDadosColetados(this ProcessoSeletivo processo, CodigoDoFormulario codigo,
        IReadOnlyList<DadoColetado> dados, CatalogoDosDadosCitados catalogo, IReadOnlyList<GrupoColetado>? grupos = null) =>
        processo.DefinirDadosColetados(codigo, dados, catalogo, grupos, PosicoesDosItens(dados ?? [], grupos));

    /// <summary>O código do formulário de inscrição, para o teste que cita termo ou aceite por formulário.</summary>
    public const string CodigoDaInscricao = "INSCRICAO";

    /// <summary>O termo do formulário de inscrição, na forma que as respostas admitidas o chaveiam.</summary>
    public static TermoNoFormulario TermoDaInscricao(string codigo) => new(CodigoDaInscricao, codigo);

    /// <summary>O código do formulário que cumpre o papel dado: o papel é o nome do teste, o código é o que o processo guarda.</summary>
    public static CodigoDoFormulario CodigoDoPapel(PapelDoFormularioDeTeste papel) => CodigoDoFormulario.Criar(papel.Codigo()).Value!;

    /// <summary>O código do formulário de inscrição, para a exigência que o teste não liga a formulário nenhum em especial.</summary>
    public static CodigoDoFormulario FormularioDaInscricao { get; } = CodigoDoPapel(PapelDoFormularioDeTeste.Inscricao);

    /// <summary>O formulário que cumpre o papel dado, na fase dada: o pedido de isenção é facultativo, os outros são obrigatórios.</summary>
    public static FormularioDeclarado DeclaradoNoPapel(PapelDoFormularioDeTeste papel, Guid? faseId) =>
        new(CodigoDoPapel(papel), faseId, papel != PapelDoFormularioDeTeste.IsencaoTaxa);

    /// <summary>O formulário do processo que cumpre o papel dado, quando o processo o tem.</summary>
    public static FormularioProcesso? FormularioDe(this ProcessoSeletivo processo, PapelDoFormularioDeTeste papel)
    {
        ArgumentNullException.ThrowIfNull(processo);
        return processo.FormularioDe(CodigoDoPapel(papel));
    }

    /// <summary>Define o formulário que cumpre o papel dado, na fase dada.</summary>
    public static Result DefinirFormulario(
        this ProcessoSeletivo processo,
        PapelDoFormularioDeTeste papel,
        Guid? faseId,
        string? titulo,
        IReadOnlyList<PaginaDoFormulario> paginas,
        IReadOnlyList<DadoColetado>? itensDaCriacao = null,
        ConsequenciaDoDescumprimento? consequenciaDaFaltaDeEnvio = null)
    {
        ArgumentNullException.ThrowIfNull(processo);
        return processo.DefinirFormulario(DeclaradoNoPapel(papel, faseId), titulo, paginas, itensDaCriacao, new(consequenciaDaFaltaDeEnvio, null), CatalogoDeTeste);
    }

    /// <summary>Remove o formulário que cumpre o papel dado.</summary>
    public static Result RemoverFormulario(this ProcessoSeletivo processo, PapelDoFormularioDeTeste papel)
    {
        ArgumentNullException.ThrowIfNull(processo);
        return processo.RemoverFormulario(CodigoDoPapel(papel), CatalogoDosDadosCitados.Vazio);
    }

    /// <summary>Substitui os termos do formulário que cumpre o papel dado.</summary>
    public static Result DefinirTermosDoFormulario(
        this ProcessoSeletivo processo, PapelDoFormularioDeTeste papel, IReadOnlyList<TermoExigidoFormulario> termos)
    {
        ArgumentNullException.ThrowIfNull(processo);
        return processo.DefinirTermosDoFormulario(CodigoDoPapel(papel), termos, CatalogoDosDadosCitados.Vazio);
    }

    public static Result DefinirTermosDoFormulario(this ProcessoSeletivo processo, CodigoDoFormulario codigo,
        IReadOnlyList<TermoExigidoFormulario> termos, CatalogoDosDadosCitados catalogo) =>
        processo.DefinirTermosDoFormulario(codigo, termos, catalogo,
            PosicoesDosTermos(termos));

    /// <summary>Substitui os itens do formulário que cumpre o papel dado.</summary>
    public static Result DefinirDadosColetados(
        this ProcessoSeletivo processo,
        PapelDoFormularioDeTeste papel,
        IReadOnlyList<DadoColetado> dadosColetados,
        IReadOnlyList<GrupoColetado>? grupos = null)
    {
        ArgumentNullException.ThrowIfNull(processo);
        return processo.DefinirDadosColetados(CodigoDoPapel(papel), dadosColetados, CatalogoDeTeste, grupos);
    }

    /// <summary>A ordem a partir da qual o teste declara os itens do formulário de inscrição.</summary>
    public static int PrimeiraOrdemDeInscricao => ConjuntoBasicoDaInscricao.Itens.Count;

    public static int IndiceDoItemDaInscricao(ProcessoSeletivo processo, string codigo) =>
        processo.DadosColetados.Where(i => i.FormularioId == processo.FormularioDe(PapelDoFormularioDeTeste.Inscricao)!.Id)
            .Select((item, indice) => (item, indice)).Single(par => par.item.DadoCodigo == codigo).indice;

    /// <summary>
    /// A avaliação de quem responde só o que aparece, para o envio cujo assunto não é o descarte do
    /// que não se aplica nem a modalidade: nenhum dado não aplicável, nada a descartar, e uma versão
    /// que não deriva a modalidade.
    /// </summary>
    public static ResultadoDaAvaliacaoDaInscricao AvaliacaoSemOcultos { get; } =
        AvaliacaoDoEnvio(new(new Dictionary<string, DadoResolvido>(StringComparer.Ordinal), [], [], [], []));

    /// <summary>A avaliação do envio com o formulário dado, numa versão que não deriva a modalidade.</summary>
    public static ResultadoDaAvaliacaoDaInscricao AvaliacaoDoEnvio(AvaliacaoFormulario formulario) =>
        new(formulario, ModalidadesDeConcorrencia.SemDerivacao, new DocumentosDaInscricao([], new Dictionary<Guid, IReadOnlyList<PendenciaDaAvaliacao>>(), []));

    public static IReadOnlyList<PaginaDoFormulario> Paginas(PapelDoFormularioDeTeste papel = PapelDoFormularioDeTeste.Inscricao)
    {
        int deslocamento = papel == PapelDoFormularioDeTeste.Inscricao ? 1 : 0;
        PaginaDoFormulario[] doTeste =
        [
            PaginaDoFormulario.Criar(new PaginaEstrutura(Secao, deslocamento, TipoPaginaFormulario.Secao, null), "Dados", null, null).Value!,
            PaginaDoFormulario.Criar(new PaginaEstrutura("REVISAO", deslocamento + 1, TipoPaginaFormulario.Bloco, BlocoSistema.RevisaoEAceite), "Revisão e aceite", null, null).Value!,
        ];
        if (deslocamento == 0)
        {
            return doTeste;
        }

        PaginaDoFormularioInput secao = ConjuntoBasicoDaInscricao.Secao;
        return [PaginaDoFormulario.Criar(new PaginaEstrutura(secao.Codigo, secao.Ordem, TipoPaginaFormulario.Secao, null), secao.Apresentacao!.Titulo!, secao.Apresentacao.Descricao, secao.Apresentacao.Aviso).Value!, .. doTeste];
    }

    /// <summary>Os itens do conjunto básico, como a escrita os monta, sem os que o teste já declara.</summary>
    /// <summary>
    /// Um dado booleano que todo formulário de inscrição de teste coleta, por ser do conjunto básico:
    /// serve de dado de elegibilidade do acréscimo onde o acréscimo não é o assunto.
    /// </summary>
    public const string DadoBooleanoDaInscricao = "DESEJA_NOME_SOCIAL";

    public static IReadOnlyList<DadoColetado> DadosBasicos(IEnumerable<string>? exceto = null)
    {
        HashSet<string> declarados = new(exceto ?? [], StringComparer.Ordinal);
        return [.. ConjuntoBasicoDaInscricao.Itens.Where(i => !declarados.Contains(i.DadoCodigo)).Select(ItemBasicoDeTeste.Basico)];
    }

    /// <summary>
    /// Os dados básicos como um formulário gravado antes do sexo civil, da identidade de gênero e da
    /// orientação sexual os tinha: sem os três, e na numeração contínua de então.
    /// </summary>
    public static IReadOnlyList<DadoColetado> DadosBasicosDeAntesDosDadosDeGenero() =>
    [
        .. DadosBasicos(["SEXO_CIVIL", "IDENTIDADE_GENERO", "ORIENTACAO_SEXUAL"]).Select(static (dado, ordem) => DadoColetadoDeTeste.Como(dado)
            .NaOrdem(ordem)
            .NaSecao(ConjuntoBasicoDaInscricao.CodigoDaSecao)
            .Construir()),
    ];

    /// <summary>Os itens que não são do conjunto básico, que o formulário de inscrição sempre coleta.</summary>
    public static IEnumerable<DadoColetado> ForaDoConjuntoBasico(this IEnumerable<DadoColetado> itens) =>
        itens.Where(static f => !ConjuntoBasicoDaInscricao.Dados.Contains(f.DadoCodigo));
    /// <summary>Define os itens da papel, criando antes o formulário mínimo quando o processo não o tem.</summary>
    public static Result DefinirItens(
        this ProcessoSeletivo processo,
        IReadOnlyList<DadoColetado> dados,
        PapelDoFormularioDeTeste papel = PapelDoFormularioDeTeste.Inscricao,
        IReadOnlyList<GrupoColetado>? grupos = null)
    {
        GarantirFormulario(processo, papel);
        if (papel != PapelDoFormularioDeTeste.Inscricao)
        {
            return processo.DefinirDadosColetados(CodigoDoPapel(papel), [.. dados.Select(f => NaSecao(f, 0))], CatalogoDeTeste, grupos);
        }

        int deslocamento = DeslocamentoDaInscricao(dados, grupos);
        return processo.DefinirDadosColetados(
            CodigoDoPapel(papel),
            [.. dados.Select(f => EhBasico(f) ? NaSecaoReservada(f) : NaSecao(f, deslocamento)), .. DadosBasicos(dados.Select(static f => f.DadoCodigo))],
            CatalogoDeTeste, grupos is null ? null : [.. grupos.Select(g => Deslocar(g, deslocamento))], PosicoesDosItens(dados, grupos));
    }

    private static int DeslocamentoDaInscricao(IReadOnlyList<DadoColetado> dados, IReadOnlyList<GrupoColetado>? grupos) =>
        dados.Any(static f => !EhBasico(f) && f.Ordem < PrimeiraOrdemDeInscricao)
            || (grupos ?? []).Any(static g => g.Ordem < PrimeiraOrdemDeInscricao) ? PrimeiraOrdemDeInscricao : 0;

    /// <summary>
    /// Define os itens de inscrição num processo que ainda não tem fase de inscrição: a fase entra no
    /// cronograma, com janela, para o formulário ter a fase que a publicação exige.
    /// </summary>
    public static Result DefinirItensComFaseDeInscricao(this ProcessoSeletivo processo, IReadOnlyList<DadoColetado> dados)
    {
        if (FaseDe(processo, PapelDoFormularioDeTeste.Inscricao) is null)
        {
            FaseCronograma inscricao = FaseDeInscricao(processo.CronogramaFases.Select(static f => f.Ordem).DefaultIfEmpty(0).Max() + 1);
            Result cronograma = processo.DefinirCronogramaFases([inscricao, .. processo.CronogramaFases], [], new([]));
            if (cronograma.IsFailure)
            {
                return cronograma;
            }
        }

        return processo.DefinirItens(dados);
    }

    /// <summary>Define o título do formulário da papel, mantendo a fase e as páginas mínimas.</summary>
    public static Result DefinirTitulo(
        this ProcessoSeletivo processo,
        string? titulo,
        PapelDoFormularioDeTeste papel = PapelDoFormularioDeTeste.Inscricao)
    {
        GarantirFormulario(processo, papel);
        FormularioProcesso formulario = processo.FormularioDe(papel) ?? throw new InvalidOperationException("O formulário esperado não foi criado.");
        return processo.DefinirFormulario(DeclaradoNoPapel(papel, formulario.FaseId), titulo, Paginas(papel), null, new(null, null), CatalogoDeTeste);
    }

    /// <summary>Define os termos da papel, criando antes o formulário mínimo quando o processo não o tem.</summary>
    public static Result DefinirTermos(
        this ProcessoSeletivo processo,
        IReadOnlyList<TermoExigidoFormulario> termos,
        PapelDoFormularioDeTeste papel = PapelDoFormularioDeTeste.Inscricao)
    {
        GarantirFormulario(processo, papel);
        return processo.DefinirTermosDoFormulario(CodigoDoPapel(papel), termos, CatalogoDosDadosCitados.Vazio);
    }

    /// <summary>
    /// Troca o cronograma do processo: o formulário de inscrição sai antes, porque é respondido
    /// numa fase que a troca remove, e volta depois, na fase de inscrição do cronograma novo. A importação do
    /// resultado que depende de fase removida também sai antes e é declarada de novo na primeira fase nova.
    /// </summary>
    public static Result TrocarCronograma(ProcessoSeletivo processo, IReadOnlyList<FaseCronograma> fases)
    {
        Result removido = RemoverFormularioDoRecurso(processo);
        if (removido.IsFailure)
            return removido;

        Result trocado = TrocarCronogramaRepondoInscricao(processo, fases);
        if (trocado.IsSuccess)
            ReporFormularioDoRecurso(processo);
        return trocado;
    }

    private static Result TrocarCronogramaRepondoInscricao(ProcessoSeletivo processo, IReadOnlyList<FaseCronograma> fases)
    {
        bool tinhaFormulario = processo.FormularioDe(PapelDoFormularioDeTeste.Inscricao) is not null;
        if (tinhaFormulario)
            processo.RemoverFormulario(CodigoDoPapel(PapelDoFormularioDeTeste.Inscricao), CatalogoDosDadosCitados.Vazio);
        Result trocado = DefinirCronogramaRepondoEtapas(processo, fases);
        if (tinhaFormulario)
            GarantirFormulario(processo, PapelDoFormularioDeTeste.Inscricao);
        return trocado;
    }

    private static Result RemoverFormularioDoRecurso(ProcessoSeletivo processo)
    {
        CodigoDoFormulario codigo = CodigoDoFormulario.Criar(HomologacaoDasInscricoesDeTeste.FormularioDoRecurso).Value!;
        return processo.FormularioDe(codigo) is null ? Result.Success() : processo.RemoverFormulario(codigo, CatalogoDosDadosCitados.Vazio);
    }

    private static void ReporFormularioDoRecurso(ProcessoSeletivo processo)
    {
        if (processo.CronogramaFases.FirstOrDefault(fase => fase.RegraRecurso?.Parametros.FormularioCodigo?.Valor == HomologacaoDasInscricoesDeTeste.FormularioDoRecurso) is { } fase)
            FormularioDoRecursoDeTeste.Definir(processo, fase.Id);
    }

    private static Result DefinirCronogramaRepondoEtapas(
        ProcessoSeletivo processo, IReadOnlyList<FaseCronograma> fases)
    {
        List<EtapaProcesso> etapasAntes = [.. processo.Etapas];
        DeclaracoesObrigatoriasDeTeste.DesfazerImportacaoDaFaseQueSai(processo, fases);
        Result trocado = processo.DefinirCronogramaFases(fases, [], ConferenciasDasFases(processo, fases));
        if (trocado.IsSuccess)
        {
            ReporEtapasDeFaseQueContinua(processo, etapasAntes, fases);
        }

        DeclaracoesObrigatoriasDeTeste.DeclararImportacaoDoResultado(processo);
        return trocado;
    }

    private static ConferenciasDasBancasPorChave ConferenciasDasFases(ProcessoSeletivo processo, IReadOnlyList<FaseCronograma> fases)
    {
        ModalidadeDaConvocacaoCopiada[] modalidades = [.. processo.DistribuicaoVagas.SelectMany(static oferta => oferta.Modalidades)
            .DistinctBy(static modalidade => modalidade.Codigo)
            .Select(static modalidade => ModalidadeDaConvocacaoCopiada.Criar(modalidade.Codigo, modalidade.ModalidadeOrigemId))];
        return new(fases.SelectMany(static fase => fase.BancasRequeridas)
            .Select(banca => new ConferenciaDaBancaDeclarada(banca.Chave, modalidades, [])));
    }

    // A poda do cronograma leva junto a etapa da fase que sai, e a troca de teste recria a fase com a mesma
    // identidade de negócio (o código) e outra origem: a etapa volta, presa à fase de mesmo código.
    private static void ReporEtapasDeFaseQueContinua(
        ProcessoSeletivo processo, List<EtapaProcesso> etapasAntes, IReadOnlyList<FaseCronograma> fases)
    {
        HashSet<Guid> sobreviventes = [.. processo.Etapas.Select(static e => e.Id)];
        List<EtapaProcesso> podadas = [.. etapasAntes.Where(e => !sobreviventes.Contains(e.Id)
            && fases.Any(f => string.Equals(f.Codigo, e.FaseCodigo, StringComparison.Ordinal)))];
        if (podadas.Count > 0)
        {
            Result reposta = processo.DefinirEtapas([.. processo.Etapas, .. podadas], new([]));
            if (reposta.IsFailure)
            {
                throw new InvalidOperationException($"A etapa podada não voltou ao cronograma de teste: {reposta.Error?.Message}");
            }
        }
    }

    /// <summary>
    /// O campo da edição do ENEM, que a inscrição pede a todo candidato quando a classificação do
    /// processo é baseada em ENEM; as opções são as edições declaradas pelo processo.
    /// </summary>
    public static DadoColetado CampoDaEdicaoDoEnem(int ordem) =>
        DadoColetadoDeTeste.Coletando(EdicoesDoEnem.Dado, ordem)
            .ComRotulo("Quais edições do ENEM você vai usar?")
            .DoTipo(TipoDeCampo.EscolhaMultipla)
            .ComObrigatoriedade(Obrigatoriedade.Sempre)
            .ComOrigem(Unifesspa.UniPlus.Selecao.Domain.Enums.OrigemValoresColeta.OpcoesDoProcesso)
            .Construir();

    /// <summary>
    /// Processo com inscrição própria publica o formulário de inscrição (UNI-REQ-0144): cria o
    /// formulário mínimo nesse caso, e só nele.
    /// </summary>
    public static void GarantirFormularioDeInscricaoPropria(ProcessoSeletivo processo, bool comDadosDaInscricao = true)
    {
        if (processo.Identidade.OrigemCandidatos == Unifesspa.UniPlus.Selecao.Domain.Enums.OrigemCandidatos.InscricaoPropria)
        {
            GarantirFormulario(processo, PapelDoFormularioDeTeste.Inscricao, comDadosDaInscricao);
        }
    }

    /// <summary>
    /// Cria, na fase de cada exigência, o formulário mínimo que ela declara e o processo ainda não tem: toda exigência
    /// pertence a um formulário. A recusa de criar o formulário (fase fora do cronograma, por exemplo) fica para o
    /// teste, que a observa na gravação das exigências.
    /// </summary>
    public static void GarantirOsFormulariosDasExigencias(ProcessoSeletivo processo, IEnumerable<DocumentoExigido> exigencias)
    {
        ArgumentNullException.ThrowIfNull(processo);
        ArgumentNullException.ThrowIfNull(exigencias);

        foreach (DocumentoExigido exigencia in exigencias.Where(e => processo.FormularioDe(e.FormularioCodigo) is null))
        {
            PapelDoFormularioDeTeste papel = CatalogoDe<PapelDoFormularioDeTeste>.Obter(exigencia.FormularioCodigo.Valor);
            processo.DefinirFormulario(
                papel, exigencia.ExigidoNaFaseId, null, Paginas(papel), papel == PapelDoFormularioDeTeste.Inscricao ? DadosBasicos() : null);
        }
    }

    /// <summary>Grava as regras de comprovação depois de criar os formulários que as exigências declaram e o processo ainda não tem.</summary>
    public static Result DefinirDocumentosExigidosNosFormulariosMinimos(this ProcessoSeletivo processo, IReadOnlyList<RegraDeComprovacao> regras)
    {
        ArgumentNullException.ThrowIfNull(processo);
        ArgumentNullException.ThrowIfNull(regras);

        GarantirOsFormulariosDasExigencias(
            processo, regras.SelectMany(static r => r.EnumerarRegraEItens()).Select(static r => r.DocumentoExigido).OfType<DocumentoExigido>());
        return processo.DefinirDocumentosExigidos(regras);
    }

    /// <summary>Cria o formulário mínimo da papel quando o processo não o tem.</summary>
    public static void GarantirFormulario(ProcessoSeletivo processo, PapelDoFormularioDeTeste papel, bool comDadosDaInscricao = true)
    {
        if (processo.FormularioDe(papel) is not null)
        {
            return;
        }

        Guid? fase = FaseDe(processo, papel);
        Result criado = processo.DefinirFormulario(DeclaradoNoPapel(papel, fase), null, Paginas(papel), papel == PapelDoFormularioDeTeste.Inscricao && comDadosDaInscricao ? DadosBasicos() : null, new(null, null), CatalogoDeTeste);
        if (criado.IsFailure)
        {
            throw new InvalidOperationException($"O formulário de teste não pôde ser criado: {criado.Error!.Message}");
        }
    }

    /// <summary>A fase de inscrição do cronograma de teste, no período dado ou no padrão de março de 2026, com ou sem a publicação prevista dela.</summary>
    public static FaseCronograma FaseDeInscricao(int ordem, DateTimeOffset? inicio = null, DateTimeOffset? fim = null, bool comPublicacao = true) => FaseCronograma.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("fase").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(
            Guid.CreateVersion7(), "INSCRICAO", Unifesspa.UniPlus.Selecao.Domain.Enums.OrigemDataFase.NoEdital, agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: true,
            coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(
            ordem, Inicio: inicio ?? new DateTimeOffset(2026, 3, 1, 12, 0, 0, TimeSpan.Zero), Fim: fim ?? new DateTimeOffset(2026, 3, 20, 12, 0, 0, TimeSpan.Zero), UnidadeResponsavel: UnidadesDeTeste.Ceps),
        new PublicacoesDaFase(Produtos: comPublicacao ? [ProdutoDaFase.Criar("INSCRICAO", Unifesspa.UniPlus.Selecao.Domain.Enums.PapelDaPublicacaoPrevista.Definitivo)] : [], RegraRecurso: null),
        bancasRequeridas: []).Value!;

    private static Guid? FaseDe(ProcessoSeletivo processo, PapelDoFormularioDeTeste papel) =>
        processo.CronogramaFases.FirstOrDefault(f => papel switch
        {
            PapelDoFormularioDeTeste.Inscricao => f.ColetaInscricao,
            PapelDoFormularioDeTeste.IsencaoTaxa => f.ColetaSolicitacaoIsencao,
            PapelDoFormularioDeTeste.Habilitacao => f.OrganizadaEmChamadas,
            _ => false,
        })?.Id;

}
