namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Classificacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Desempate;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Opcoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Prazos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public static class PendenciasDosFormularios
{
    /// <summary>
    /// O dado que os formulários da inscrição já coletavam continua coletado por eles, no mesmo papel: quem se inscreveu
    /// numa versão anterior o informou, e os outros formulários e as versões seguintes contam com ele (UNI-REQ-0144).
    /// Sem versão publicada, nada foi coletado ainda.
    /// </summary>
    internal static DomainError? PendenciaDeDadoJaColetadoRemovido(ConfiguracaoDeclarada configuracao, HistoricoDasVersoesPublicadas historico)
    {
        IReadOnlySet<Guid> daInscricao = configuracao.IdsDaInscricao();
        return historico.Falha ?? (historico.Dados?.PrimeiroDaInscricaoQueDeixaDeSerColetado(
            configuracao.Coleta.Itens.Where(f => f.FormularioId is { } id && daInscricao.Contains(id)),
            configuracao.Coleta.GruposColetados.Where(g => g.FormularioId is { } id && daInscricao.Contains(id))) is { } retirado
            ? new DomainError(
                RetificacaoErrorCodes.DadoJaColetadoRemovido,
                $"O dado '{retirado}' já é coletado pelos formulários da inscrição do edital publicado: a retificação não o retira deles nem o passa de item para campo de grupo, ou de um grupo para outro.")
            : null);
    }

    /// <summary>
    /// A obrigatoriedade dos formulários, conferida como a regra de formulários por fase a declara (UNI-REQ-0144):
    /// a inscrição pelo sistema tem ao menos um formulário obrigatório na fase que coleta inscrição, e o
    /// resultado importado não tem formulário nela.
    /// </summary>
    internal static IReadOnlyList<FieldError> PendenciasDaInscricao(ConfiguracaoDeclarada configuracao) =>
        RecusasDe(configuracao, CodigosDaInscricao);

    /// <summary>
    /// A janela do pedido de isenção, conferida como a regra de formulários por fase a declara (UNI-REQ-0144):
    /// o formulário da janela é facultativo, só o processo que cobra taxa o tem e o que cobra taxa tem ao menos um.
    /// </summary>
    internal static IReadOnlyList<FieldError> PendenciasDaIsencao(ConfiguracaoDeclarada configuracao) =>
        RecusasDe(configuracao, CodigosDaIsencao);

    /// <summary>
    /// Toda fase organizada em chamadas tem ao menos um formulário obrigatório (UNI-REQ-0552): uma pendência por
    /// fase, na ordem do cronograma, cada uma com o campo da fase no documento.
    /// </summary>
    internal static IReadOnlyList<FieldError> PendenciasDasChamadas(ConfiguracaoDeclarada configuracao) =>
        RecusasDe(configuracao, CodigosDasChamadas);

    /// <summary>
    /// A primeira fase depois da importação tem o formulário obrigatório dos dados básicos que a importação não traz
    /// (UNI-REQ-0017).
    /// </summary>
    internal static IReadOnlyList<FieldError> PendenciasDaPrimeiraFaseDepoisDaImportacao(ConfiguracaoDeclarada configuracao) =>
        RecusasDe(configuracao, CodigosDaPosImportacao);

    private static readonly string[] CodigosDaInscricao =
    [
        FormularioProcessoErrorCodes.InscricaoSemFormularioObrigatorio,
        FormularioProcessoErrorCodes.InscricaoEmResultadoImportado,
    ];

    private static readonly string[] CodigosDaIsencao =
    [
        FormularioProcessoErrorCodes.FormularioDaIsencaoObrigatorio,
        FormularioProcessoErrorCodes.TaxaSemFormularioDeIsencao,
        FormularioProcessoErrorCodes.IsencaoSemTaxa,
    ];

    private static readonly string[] CodigosDasChamadas = [FormularioProcessoErrorCodes.ChamadasSemFormularioObrigatorio];

    private static readonly string[] CodigosDaPosImportacao = [FormularioProcessoErrorCodes.PosImportacaoSemFormularioObrigatorio];

    private static IReadOnlyList<FieldError> RecusasDe(ConfiguracaoDeclarada configuracao, string[] codigos) =>
        [.. RecusasDaObrigatoriedade(configuracao).Where(recusa => codigos.Contains(recusa.Error.Code))];

    private static IEnumerable<FieldError> RecusasDaObrigatoriedade(ConfiguracaoDeclarada configuracao) =>
        ObrigatoriedadeDosFormularios.Conferir(
            ProcessoDosFormularios.De(configuracao),
            ColetaDoFormulario.DosFormularios(configuracao),
            configuracao.Cronograma.CronogramaFases,
            configuracao.Origem);

    /// <summary>
    /// Os formulários da inscrição coletam, juntos, todo o conjunto básico de dados do candidato, na seção
    /// reservada: a escrita o garante, e a publicação recusa o conjunto a que falta algum dado básico nela.
    /// </summary>
    internal static DomainError? PendenciaDoConjuntoBasico(ConfiguracaoDeclarada configuracao)
    {
        if (configuracao.DaInscricao().Count == 0)
        {
            return null;
        }

        HashSet<string> coletados = DadosColetadosNaSecaoDosDadosBasicos(configuracao);
        int faltam = ConjuntoBasicoDaInscricao.Dados.Count(f => !coletados.Contains(f));
        return faltam == 0
            ? null
            : new DomainError(
                FormularioProcessoErrorCodes.InscricaoSemConjuntoBasico,
                $"Os formulários da inscrição não coletam {faltam} dos dados básicos do candidato. Grave de novo o formulário e, depois, os itens dele: a gravação repõe a seção dos dados básicos.");
    }

    private static HashSet<string> DadosColetadosNaSecaoDosDadosBasicos(ConfiguracaoDeclarada configuracao)
    {
        IReadOnlySet<Guid> daInscricao = configuracao.IdsDaInscricao();
        return new(
            configuracao.Coleta.Itens.Where(f => f.FormularioId is { } id && daInscricao.Contains(id)
                    && string.Equals(f.PaginaCodigo, ConjuntoBasicoDaInscricao.CodigoDaSecao, StringComparison.Ordinal))
                .Select(static f => f.DadoCodigo),
            StringComparer.Ordinal);
    }

    /// <summary>
    /// Com inscrição própria e cálculo local pelas notas do ENEM, algum formulário da inscrição pede a todo
    /// candidato as edições do ENEM que pretende informar. O sistema escolhe a melhor entre elas para a classificação.
    /// O item aceita várias escolhas, é obrigatório sempre, sem exibição condicional, fora de grupo e numa seção
    /// que não se esconde, em formulário obrigatório.
    /// </summary>
    public static DomainError? PendenciaDaEdicaoDoEnem(ConfiguracaoDeclarada configuracao)
    {
        ArgumentNullException.ThrowIfNull(configuracao);

        if (!RegrasDasOpcoesDoDado.ProcessoUsaEdicoesDoEnem(configuracao))
        {
            return null;
        }

        return configuracao.DaInscricao().Any(formulario => formulario.Obrigatorio && PedeAEdicaoDoEnem(configuracao, formulario))
            ? null
            : new DomainError(
                FormularioProcessoErrorCodes.InscricaoSemEdicaoDoEnem,
                "A classificação usa as notas do ENEM, e os formulários da inscrição não pedem as edições do ENEM a todo candidato: o campo deve aceitar várias escolhas, ser obrigatório sempre, ficar fora de grupo e não ter exibição condicional.");
    }

    private static bool PedeAEdicaoDoEnem(ConfiguracaoDeclarada configuracao, FormularioProcesso formulario) =>
        configuracao.Coleta.ItensDo(formulario).Any(item =>
            string.Equals(item.DadoCodigo, EdicaoDoEnem.Dado, StringComparison.Ordinal) && item.TipoDeCampo == TipoDeCampo.EscolhaMultipla && formulario.PedeATodoCandidato(item));

    /// <summary>
    /// As edições do ENEM só existem com inscrição própria e cálculo local pelo ENEM: nenhum formulário as coleta fora
    /// disso, nem em grupo. Estática para que o codec confira o envelope pela mesma regra.
    /// </summary>
    public static DomainError? EdicaoDoEnemSemClassificacaoEnem(
        IEnumerable<DadoColetado> campos, OrigemCandidatos origem, ConfiguracaoClassificacao? classificacao)
    {
        ArgumentNullException.ThrowIfNull(campos);

        return !RegrasDasOpcoesDoDado.ProcessoUsaEdicoesDoEnem(origem, classificacao)
            && campos.Any(static f => string.Equals(f.DadoCodigo, EdicaoDoEnem.Dado, StringComparison.Ordinal))
            ? new DomainError(
                FormularioProcessoErrorCodes.EdicaoDoEnemSemClassificacaoEnem,
                "Um formulário pede as edições do ENEM, mas o processo não tem inscrição própria com cálculo local pelas notas do ENEM: retire o campo ou ajuste a classificação e a origem dos candidatos.")
            : null;
    }

    /// <summary>
    /// Todo formulário tem a fase em que é respondido, e ela continua no cronograma — a definição confere quando
    /// a fase é informada, e o cronograma pode ter mudado depois. A estrutura das páginas se confere de novo contra
    /// o cronograma de hoje: o formulário que serve à fase de inscrição tem as seções que ela pede.
    /// </summary>
    internal static DomainError? PendenciaDaFaseDosFormularios(ConfiguracaoDeclarada configuracao) =>
        FormulariosEmOrdem(configuracao)
            .Select(formulario => RecusaDaFaseFaltanteOuForaDaRegra(configuracao, formulario) ?? RecusaDaEstruturaDasPaginas(configuracao, formulario))
            .FirstOrDefault(static recusa => recusa is not null);

    private static DomainError? RecusaDaFaseFaltanteOuForaDaRegra(ConfiguracaoDeclarada configuracao, FormularioProcesso formulario) =>
        formulario.FaseId is not { } fase
            ? new DomainError(
                FormularioProcessoErrorCodes.SemFase,
                "O formulário ainda não declara a fase em que é respondido.")
            : RegrasDosFormularios.RecusaDaFaseForaDoCronograma(configuracao, fase);

    private static DomainError? RecusaDaEstruturaDasPaginas(ConfiguracaoDeclarada configuracao, FormularioProcesso formulario) =>
        EstruturaFormulario.ValidarPaginas(configuracao.Estrutura(formulario.Declarado), formulario.Estrutura) is [{ } primeira, ..]
            ? primeira.Error
            : null;

    private static IOrderedEnumerable<FormularioProcesso> FormulariosEmOrdem(ConfiguracaoDeclarada configuracao) =>
        configuracao.Coleta.Formularios.OrderBy(static formulario => formulario.Codigo, CodigoDoFormulario.OrdemOrdinal);

    /// <summary>Todo item publicado está numa seção do seu formulário, na ordem das seções.</summary>
    internal static DomainError? PendenciaDosItensForaDeSecao(ConfiguracaoDeclarada configuracao)
    {
        foreach (FormularioProcesso formulario in FormulariosEmOrdem(configuracao))
        {
            if (EstruturaFormulario.ValidarItens(formulario.Estrutura, RegrasDosFormularios.ItensDoFormulario(configuracao, formulario)) is [{ } primeiro, ..])
            {
                return new DomainError(FormularioProcessoErrorCodes.ItemForaDeSecao, primeiro.Error.Message);
            }
        }

        return null;
    }

    /// <summary>
    /// O mesmo teto da gravação, conferido de novo na publicação: uma gravação feita fora do
    /// agregado não publica formulário que o PUT seguinte da mesma lista recusaria.
    /// </summary>
    internal static DomainError? PendenciaDosItensEmExcesso(ConfiguracaoDeclarada configuracao) =>
        FormulariosEmOrdem(configuracao)
            .Select(formulario => FormaDoItem.ValidarQuantidade(CitacoesDosFormularios.QuantidadeNoTeto(
                configuracao.Coleta.ItensDo(formulario).Count(), configuracao.Coleta.GruposDo(formulario))))
            .FirstOrDefault(static erros => erros.Count > 0) is [var excesso, ..]
            ? excesso.Error
            : null;

    /// <summary>
    /// Termo exigido cuja versão ainda não definiu a forma de aceite não é publicável
    /// (UNI-REQ-0086): só o registro digital, com ou sem o endereço IP, é forma resolvida.
    /// </summary>
    internal static DomainError? PendenciaDeTermoSemFormaDeAceite(ConfiguracaoDeclarada configuracao) =>
        configuracao.Coleta.TermosExigidos.FirstOrDefault(static t => t.SemFormaDeAceite) is { } termo
            ? new DomainError(
                TermoExigidoFormularioErrorCodes.SemFormaDeAceite,
                "A versão do termo exigido não tem forma de aceite definida; escolha uma versão com registro digital.")
            : null;
}
