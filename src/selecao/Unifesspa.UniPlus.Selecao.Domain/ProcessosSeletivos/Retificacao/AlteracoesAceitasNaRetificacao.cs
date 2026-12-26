namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Manifestacao;

/// <summary>Confere as diferenças aceitas na retificação.</summary>
public static class AlteracoesAceitasNaRetificacao
{
    public const string ListaDasAlteracoesAceitas = "mudanças no início e no fim de fases e etapas, mudança de fase de etapa que ainda não começou, retirada de fase e de etapa que ainda não começaram, pré-análise e público de etapa em fase não iniciada, inclusão e retirada de exigências de documento, inclusão de nova fase e de nova etapa com seus motivos, inclusão de bancas novas, retirada de banca sem designação de pessoa em fase ou etapa não iniciada, composição, modo de decisão, itens de conferência e declaração de impedimento de quem avaliou de bancas mantidas em fase não iniciada, modalidades da convocação atendidas por essas bancas, banca responsável de item de publicação prevista em fase não iniciada e sem publicação do item, lista de assinantes de fase, enquanto nenhum item atingido tiver sido publicado, inclusão de formulário ao fim, retirada de formulário facultativo e mudança de formulário facultativo para obrigatório, mudança da opção de enviar com o cadastro em análise em formulário de fase não concluída e declaração de manifestação de interesse quando não prevista, troca da ordem de remanejamento pela declaração do preenchimento das vagas e mudança do preenchimento das vagas já publicado e da versão da regra de ordem de alocação enquanto nenhum resultado da classificação tiver sido publicado";
    private const string Inicio = "inicio";
    private const string Fim = "fim";
    private const string OrientacaoDaExigenciaPublicada = "A retificação não muda exigência de documento já publicada. Para mudar este valor, retire a exigência e inclua outra, com chave nova.";

    public static IReadOnlyList<FieldError> Conferir(AlteracoesDoDocumento alteracoes, ManifestacaoDeInteresse? manifestacaoPublicada = null, IReadOnlyList<FormularioDeclarado>? formulariosDaBase = null, SituacaoDoPreenchimentoPublicado? situacao = null, IReadOnlySet<Guid>? fasesRetiradas = null)
    {
        ArgumentNullException.ThrowIfNull(alteracoes);

        return
        [
            .. alteracoes.Itens
                .Where(alteracao => !Aceita(alteracao, alteracoes, manifestacaoPublicada, formulariosDaBase, situacao, fasesRetiradas) && !DentroDeParteIncluida(alteracao, alteracoes))
                .DistinctBy(static alteracao => (alteracao.Ponteiro, alteracao.Bloco == AlteracoesDoDocumento.PonteiroDosFormularios ? alteracao.Chave : null))
                .Select(alteracao => new FieldError(alteracao.Ponteiro, Recusa(alteracao, formulariosDaBase, situacao),
                    Identificadores: IdentificadoresDoFormulario(alteracao))),
        ];
    }

    internal static IReadOnlyList<IdentificadorDoItem>? IdentificadoresDoFormulario(AlteracoesDoDocumento.Alteracao alteracao) =>
        alteracao is { Bloco: AlteracoesDoDocumento.PonteiroDosFormularios, Chave: not null }
            ? [IdentificacaoDosItensDaCausa.IdentificadorDoFormulario(alteracao.Chave)] : null;

    private static bool Aceita(AlteracoesDoDocumento.Alteracao alteracao, AlteracoesDoDocumento alteracoes, ManifestacaoDeInteresse? manifestacaoPublicada, IReadOnlyList<FormularioDeclarado>? formulariosDaBase, SituacaoDoPreenchimentoPublicado? situacao, IReadOnlySet<Guid>? fasesRetiradas) =>
        MudancaDoPreenchimentoNaRetificacao.Aceita(alteracao, alteracoes, situacao)
        || MudancaDaOrdemDeAlocacaoNaRetificacao.Aceita(alteracao, situacao)
        || MudancaDeFaseOuEtapaAceita(alteracao)
        || alteracao.Bloco == "/motivosDeDecisao"
        || MudancaDaIdentificacaoOuManifestacaoAceita(alteracao, manifestacaoPublicada)
        || MudancaDeBancaAceita(alteracao)
        || DocumentosExigidos(alteracao)
        || EnvioComOCadastroEmAnalise(alteracao)
        || FormulariosAceitosNaRetificacao.Aceita(alteracao, formulariosDaBase, fasesRetiradas);

    private static bool MudancaDaIdentificacaoOuManifestacaoAceita(AlteracoesDoDocumento.Alteracao alteracao, ManifestacaoDeInteresse? manifestacaoPublicada) =>
        alteracao.Ponteiro == "/identificacao/tipoDeAtoDeReferenciaDaAnalise"
        || (manifestacaoPublicada is null && alteracao.Ponteiro == "/manifestacaoDeInteresse");

    private static bool MudancaDeFaseOuEtapaAceita(AlteracoesDoDocumento.Alteracao alteracao) =>
        PrazoDaParte(alteracao) || DeclaracaoDaFaseOuEtapa(alteracao) || ParteIncluida(alteracao) || ParteRetirada(alteracao) || AssinantesDaFase(alteracao);

    private static bool AssinantesDaFase(AlteracoesDoDocumento.Alteracao alteracao) => MudancaNosAssinantesDaFase.De(alteracao) is not null;

    private static bool DocumentosExigidos(AlteracoesDoDocumento.Alteracao alteracao) =>
        ParteDaExigencia(alteracao)
        || alteracao.Ponteiro.StartsWith(AlteracoesDoDocumento.PonteiroDasRegrasDeComprovacao + "/", StringComparison.Ordinal)
        || alteracao.Ponteiro == AlteracoesDoDocumento.PonteiroDasRegrasDeComprovacao;

    internal static bool EnvioComOCadastroEmAnalise(AlteracoesDoDocumento.Alteracao alteracao) =>
        FormulariosAceitosNaRetificacao.CampoDoFormulario(alteracao, "permiteEnviarComOCadastroEmAnalise");

    private static bool MudancaDeBancaAceita(AlteracoesDoDocumento.Alteracao alteracao) =>
        BancaIncluida(alteracao) || BancaRetirada.Corresponde(alteracao) || MudancaDaBancaMantida.De(alteracao) is not null
        || MudancaDaBancaResponsavelDoProduto.De(alteracao) is not null;

    private static bool PrazoDaParte(AlteracoesDoDocumento.Alteracao alteracao) =>
        alteracao.Chave is not null && alteracao.Bloco is AlteracoesDoDocumento.BlocoDasFases or AlteracoesDoDocumento.BlocoDasEtapas
        && alteracao.Campo is Inicio or Fim;

    private static bool ChaveDePreAnaliseDaFase(AlteracoesDoDocumento.Alteracao alteracao) =>
        alteracao.Bloco == AlteracoesDoDocumento.BlocoDasFases && alteracao.Chave is not null && alteracao.Campo == "etapaDePreAnaliseChave";

    private static bool DeclaracaoDaFaseOuEtapa(AlteracoesDoDocumento.Alteracao alteracao) =>
        ChaveDePreAnaliseDaFase(alteracao) || CondicaoDoPublicoDaEtapa(alteracao) || FaseDaEtapa(alteracao) || UnidadeDasBancasDaEtapa(alteracao);

    internal static bool FaseDaEtapa(AlteracoesDoDocumento.Alteracao alteracao) =>
        alteracao.Bloco == AlteracoesDoDocumento.BlocoDasEtapas && alteracao.Chave is not null
        && alteracao.Campo == "faseChave" && alteracao.Tipo == TipoDaAlteracao.CampoAlterado;

    internal static bool CondicaoDoPublicoDaEtapa(AlteracoesDoDocumento.Alteracao alteracao) =>
        alteracao.Bloco == AlteracoesDoDocumento.BlocoDasEtapas && alteracao.Chave is not null
        && (alteracao.Campo == "condicaoDoPublico" || alteracao.Campo?.StartsWith("condicaoDoPublico/", StringComparison.Ordinal) == true);

    /// <summary>As alterações aceitas, com a unidade que cuida das bancas da etapa.</summary>
    public const string ListaComAUnidadeDasBancas = ListaDasAlteracoesAceitas + ", e inclusão, troca e retirada da unidade que cuida das bancas de etapa em fase não iniciada";

    internal static bool UnidadeDasBancasDaEtapa(AlteracoesDoDocumento.Alteracao alteracao) =>
        alteracao.Bloco == AlteracoesDoDocumento.BlocoDasEtapas && alteracao.Chave is not null && alteracao.Campo == "unidadeDasBancasCodigo";

    internal static bool ParteIncluida(AlteracoesDoDocumento.Alteracao alteracao) =>
        alteracao.Bloco is AlteracoesDoDocumento.BlocoDasFases or AlteracoesDoDocumento.BlocoDasEtapas && alteracao.Chave is not null
        && alteracao.Campo is null && alteracao.Tipo == TipoDaAlteracao.ParteIncluida;

    internal static bool ParteRetirada(AlteracoesDoDocumento.Alteracao alteracao) =>
        alteracao.Bloco is AlteracoesDoDocumento.BlocoDasFases or AlteracoesDoDocumento.BlocoDasEtapas && alteracao.Chave is not null
        && alteracao.Campo is null && alteracao.Tipo == TipoDaAlteracao.ParteRetirada;

    /// <summary>Indica a inclusão de banca em fase ou etapa existente.</summary>
    public static bool BancaIncluida(AlteracoesDoDocumento.Alteracao alteracao)
    {
        ArgumentNullException.ThrowIfNull(alteracao);
        return AlteracoesDoDocumento.BancaNaListaDoLugar(alteracao, TipoDaAlteracao.ParteIncluida);
    }

    private static bool DentroDeParteIncluida(AlteracoesDoDocumento.Alteracao alteracao, AlteracoesDoDocumento alteracoes) =>
        alteracoes.Itens.Any(incluida => ParteIncluida(incluida)
            && alteracao.Ponteiro.StartsWith(incluida.Ponteiro + "/", StringComparison.Ordinal));

    private static bool ParteDaExigencia(AlteracoesDoDocumento.Alteracao alteracao) =>
        alteracao.Bloco == AlteracoesDoDocumento.PonteiroDasExigencias && alteracao.Chave is not null
        && alteracao.Tipo is TipoDaAlteracao.ParteIncluida or TipoDaAlteracao.ParteRetirada;

    private static DomainError Recusa(AlteracoesDoDocumento.Alteracao alteracao, IReadOnlyList<FormularioDeclarado>? daBase, SituacaoDoPreenchimentoPublicado? situacao) =>
        MudancaDoPreenchimentoNaRetificacao.Recusa(alteracao, situacao) ?? MudancaDaOrdemDeAlocacaoNaRetificacao.Recusa(alteracao, situacao)
        ?? new(RetificacaoErrorCodes.AlteracaoAindaNaoAceita, ValorDeExigenciaPublicada(alteracao) ? OrientacaoDaExigenciaPublicada : OrientacaoDaAlteracao(alteracao, daBase));

    private static bool ValorDeExigenciaPublicada(AlteracoesDoDocumento.Alteracao alteracao) =>
        alteracao.Bloco == AlteracoesDoDocumento.PonteiroDasExigencias && alteracao.Chave is not null && alteracao.Tipo == TipoDaAlteracao.CampoAlterado;

    private static string OrientacaoDaAlteracao(AlteracoesDoDocumento.Alteracao alteracao, IReadOnlyList<FormularioDeclarado>? daBase) =>
        (alteracao.Tipo == TipoDaAlteracao.ParteRetirada || FormulariosAceitosNaRetificacao.CampoDoFormulario(alteracao, "obrigatorio")
            ? daBase?.Any(f => f.Codigo.Valor == alteracao.Chave && f.Obrigatorio) == true ? FormulariosAceitosNaRetificacao.Orientacao(alteracao) : null
            : FormulariosAceitosNaRetificacao.Orientacao(alteracao)) ?? (alteracao.Campo is null
            ? $"A retificação aceita {ListaComAUnidadeDasBancas}."
            : $"A retificação ainda não aceita mudar este valor. São aceitas {ListaComAUnidadeDasBancas}.");
}
