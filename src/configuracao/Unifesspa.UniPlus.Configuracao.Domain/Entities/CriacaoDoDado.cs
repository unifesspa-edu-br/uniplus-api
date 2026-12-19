namespace Unifesspa.UniPlus.Configuracao.Domain.Entities;

using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;

using static Unifesspa.UniPlus.Configuracao.Domain.Entities.ConferenciaDaDefinicaoDoDado;

/// <summary>
/// Monta o dado do candidato novo: a factory do vocabulário e os três cadastros do administrador (declarado,
/// derivado por regra e agregado sobre grupo repetível), com os eixos que cada um infere e a
/// conferência do agregado contra o dado de membro. As violações independentes acumulam (ADR-0125).
/// </summary>
public static class CriacaoDoDado
{
    /// <summary>
    /// Factory do vocabulário: valida o código, o nome, o domínio, a cardinalidade, a fonte
    /// dos valores, o formato, o ponto de resolução, o vínculo, o escopo e a proteção de dados. As
    /// violações independentes são acumuladas (ADR-0125); a que depende de outro campo só é
    /// conferida quando esse campo é válido.
    /// </summary>
    public static Result<DadoCandidato> Criar(
        DescritivoDoDado descritivo,
        OrigemDado origem,
        string binding,
        DefinicaoDoDado definicao,
        bool sistema)
    {
        ArgumentNullException.ThrowIfNull(descritivo);
        ArgumentNullException.ThrowIfNull(definicao);

        return new ConferenciaDoNovoDado(descritivo, origem, binding, definicao, sistema).Conferir();
    }

    /// <summary>
    /// Cadastro de dado pelo administrador (ADR-0136): sempre declarado, com o vínculo ao campo de
    /// formulário gerado a partir do código, e nunca de sistema.
    /// </summary>
    public static Result<DadoCandidato> CriarDoAdministrador(DescritivoDoDado descritivo, DefinicaoDoDado definicao)
    {
        ArgumentNullException.ThrowIfNull(descritivo);

        return Criar(
            descritivo, OrigemDado.Declarado, VinculoDeDado.De(MecanismoDoVinculo.CampoFormulario, CodigoNormalizado(descritivo)),
            definicao, sistema: false);
    }

    /// <summary>
    /// Cadastro de derivado por regra pelo administrador (ADR-0136): booleano, verdadeiro quando
    /// alguma regra ativa, ou categórico de valores próprios, com a união das contribuições. A
    /// cardinalidade e a fonte saem do domínio, então a definição não as traz. As regras padrão vêm
    /// depois, por <see cref="DadoCandidato.DefinirRegrasPadrao"/>, porque citam os valores que o
    /// categórico ainda vai receber.
    /// </summary>
    public static Result<DadoCandidato> CriarDerivadoDoAdministrador(DescritivoDoDado descritivo, DefinicaoDoDado definicao)
    {
        ArgumentNullException.ThrowIfNull(descritivo);
        ArgumentNullException.ThrowIfNull(definicao);

        Result<DadoCandidato> criado = Criar(
            descritivo, OrigemDado.Calculado, VinculoDeDado.De(MecanismoDoVinculo.RegraDeDerivacao, CodigoNormalizado(descritivo)),
            ComEixosInferidosDoDerivado(definicao), sistema: false);
        List<FieldError> recusasDoDominio = [];

        // Com o domínio recusado, o que depende dele (formato, fonte) não é conferido.
        return ConferirDominioDoDerivado(recusasDoDominio, definicao.Dominio)
            ? criado
            : Result<DadoCandidato>.ValidationFailure(
                [.. recusasDoDominio, .. criado.Errors.Where(static e => e.Field is not ("dominio" or "formato" or "fonteValores"))]);
    }

    private static DefinicaoDoDado ComEixosInferidosDoDerivado(DefinicaoDoDado definicao)
    {
        (QuantidadeDeValores cardinalidade, FonteValoresDado? fonteValores) = EixosInferidosDoDerivado(definicao.Dominio.Valor);
        return definicao with { Cardinalidade = cardinalidade, FonteValores = fonteValores, Formato = null };
    }

    /// <summary>
    /// Cadastro do agregado sobre grupo repetível pelo administrador (ADR-0138, UNI-REQ-0146): o
    /// vínculo <c>RESUMO_DE_GRUPO:</c> aponta o dado de membro, que precisa existir, estar ativo e ser
    /// dado declarado de membro de grupo de domínio que agrega. O domínio, a cardinalidade e a fonte
    /// dos valores saem do dado de membro — booleano dá "existe membro que…", categórico dá "valores
    /// presentes" —, e o agregado não tem valores próprios; a definição traz só o ponto de resolução e a
    /// proteção de dados. Não protege menos nem resolve antes do dado de membro. As recusas se acumulam
    /// (ADR-0125); sem dado de membro válido, as que dependem dele não são conferidas.
    /// </summary>
    public static Result<DadoCandidato> CriarAgregadoDoAdministrador(
        DescritivoDoDado descritivo,
        string dadoDeMembroCodigo,
        CatalogoDeDados catalogo,
        DefinicaoDoDado definicao)
    {
        ArgumentNullException.ThrowIfNull(descritivo);
        ArgumentNullException.ThrowIfNull(catalogo);
        ArgumentNullException.ThrowIfNull(definicao);

        string membroCodigo = dadoDeMembroCodigo?.Trim() ?? string.Empty;
        DadoCandidato? membro = catalogo.Dados.FirstOrDefault(f => string.Equals(f.Codigo, membroCodigo, StringComparison.Ordinal));
        return CriarAgregadoSobre(descritivo, membro, membroCodigo, catalogo, definicao);
    }

    private static Result<DadoCandidato> CriarAgregadoSobre(
        DescritivoDoDado descritivo, DadoCandidato? membro, string membroCodigo, CatalogoDeDados catalogo, DefinicaoDoDado definicao)
    {
        List<FieldError> erros = [];
        OperacaoAgregado? operacao = AgregadoDeGrupo.OperacaoDoDominio(membro?.Dominio);
        bool membroValido = ConferirDadoDeMembro(erros, membro, operacao);
        Result<DadoCandidato> criado = Criar(
            descritivo, OrigemDado.Calculado, VinculoDeDado.De(MecanismoDoVinculo.ResumoDeGrupo, membroCodigo),
            ComEixosInferidosDoAgregado(definicao, operacao, membro?.FonteValores), sistema: false);
        erros.AddRange(RecusasDoCadastroDoAgregado(criado, membroValido));
        if (membroValido)
        {
            ConferirContraOMembro(erros, membro!, definicao.PontoResolucao, definicao.ClassificacaoProtecao, catalogo);
        }

        return erros.Count > 0 ? Result<DadoCandidato>.ValidationFailure(erros) : criado;
    }

    // As recusas que dependem do dado de membro só valem com ele válido; sem ele, o domínio e a fonte
    // não foram inferidos e as recusas desses campos não orientam. A proteção e o ponto de resolução se
    // comparam com os do dado de membro sempre que o campo é válido, independentemente dos outros.
    private static IEnumerable<FieldError> RecusasDoCadastroDoAgregado(Result<DadoCandidato> criado, bool membroValido) =>
        membroValido ? criado.Errors : criado.Errors.Where(static e => e.Field is not ("dominio" or "fonteValores" or "binding"));

    private static string CodigoNormalizado(DescritivoDoDado descritivo) => descritivo.Codigo?.Trim() ?? string.Empty;

    private static DefinicaoDoDado ComEixosInferidosDoAgregado(DefinicaoDoDado definicao, OperacaoAgregado? operacao, FonteValoresDado? fonteDoMembro)
    {
        (TipoDoDado dominio, QuantidadeDeValores cardinalidade, FonteValoresDado? fonteValores) = EixosInferidosDoAgregado(operacao, fonteDoMembro);
        return definicao with { Dominio = dominio, Cardinalidade = cardinalidade, FonteValores = fonteValores, Formato = null, Escopo = EscopoDado.Candidato };
    }

    private static bool ConferirDadoDeMembro(List<FieldError> erros, DadoCandidato? membro, OperacaoAgregado? operacao)
    {
        if (!RegistrarRecusa(erros, "dadoDeMembro", RecusaDoDadoDeMembro(membro)))
        {
            return false;
        }

        RegistrarRecusa(erros, "dadoDeMembro", RecusaDoDadoDeMembroDesativado(membro!));
        return RegistrarRecusa(erros, "dadoDeMembro", RecusaDoAgregadoSobreDominioQueNaoAgrega(operacao));
    }

    private static (string Codigo, string Mensagem)? RecusaDoDadoDeMembro(DadoCandidato? membro) => membro switch
    {
        null => (DadoCandidatoErrorCodes.AgregadoSemDadoDeMembro, "O dado de membro não pertence ao catálogo."),
        { Escopo: not EscopoDado.MembroGrupo } or { Origem: not OrigemDado.Declarado } => (
            DadoCandidatoErrorCodes.AgregadoSobreDadoQueNaoEhCampoDeGrupo,
            "O dado deve ser declarado de membro de grupo: o agregado resume o que cada membro respondeu."),
        _ => null,
    };

    private static (string Codigo, string Mensagem)? RecusaDoAgregadoSobreDominioQueNaoAgrega(OperacaoAgregado? operacao) =>
        operacao is null
            ? (DadoCandidatoErrorCodes.AgregadoSobreDominioQueNaoAgrega, "O agregado resume dado de membro booleano (existe membro que…) ou categórico (valores presentes).")
            : null;

    private static (string Codigo, string Mensagem)? RecusaDoDadoDeMembroDesativado(DadoCandidato membro) =>
        membro.Ativo
            ? null
            : (VinculoCatalogoErrorCodes.DadoDesativado, $"O dado do candidato '{membro.Nome}', de membro de grupo, está desativado no catálogo e não aceita vínculo novo.");

    /// <summary>A quantidade de valores e a fonte que o derivado por regra infere do próprio tipo do dado.</summary>
    internal static (QuantidadeDeValores Cardinalidade, FonteValoresDado? FonteValores) EixosInferidosDoDerivado(TipoDoDado? tipo) =>
        tipo == TipoDoDado.Opcao
            ? (QuantidadeDeValores.VariosValores, FonteValoresDado.Catalogo)
            : (QuantidadeDeValores.ValorUnico, null);

    /// <summary>
    /// O domínio, a cardinalidade e a fonte que o agregado infere da operação sobre o dado de membro:
    /// valores presentes dá categórico multivalorado com a fonte do membro, e o restante dá booleano.
    /// </summary>
    internal static (TipoDoDado Dominio, QuantidadeDeValores Cardinalidade, FonteValoresDado? FonteValores) EixosInferidosDoAgregado(
        OperacaoAgregado? operacao, FonteValoresDado? fonteDoMembro) =>
        operacao == OperacaoAgregado.ValoresPresentes
            ? (TipoDoDado.Opcao, QuantidadeDeValores.VariosValores, fonteDoMembro)
            : (TipoDoDado.SimOuNao, QuantidadeDeValores.ValorUnico, null);

    /// <summary>
    /// O agregado não protege menos nem resolve antes do dado de membro: a recusa vai no campo do
    /// eixo, e só quando o eixo informado é válido.
    /// </summary>
    internal static void ConferirContraOMembro(
        List<FieldError> erros,
        DadoCandidato membro,
        string pontoResolucao,
        CodigoInformado<ClassificacaoDeProtecao> classificacaoProtecao,
        CatalogoDeDados catalogo)
    {
        RegistrarRecusa(erros, "classificacaoProtecao", RecusaDaProtecaoAbaixoDoMembro(membro, classificacaoProtecao));
        string ponto = pontoResolucao?.Trim() ?? string.Empty;
        RegistrarRecusa(erros, "pontoResolucao", RecusaDoPontoAnteriorAoMembro(membro, ponto, catalogo));
    }

    private static (string Codigo, string Mensagem)? RecusaDaProtecaoAbaixoDoMembro(
        DadoCandidato membro, CodigoInformado<ClassificacaoDeProtecao> classificacaoProtecao) =>
        classificacaoProtecao.Valor is { } valor && valor < membro.ClassificacaoProtecao
            ? (DadoCandidatoErrorCodes.ClassificacaoAbaixoDaDependencia,
                $"O agregado revela o que se sabe de '{membro.Codigo}' e não pode ter proteção de dados mais fraca que a dele.")
            : null;

    private static (string Codigo, string Mensagem)? RecusaDoPontoAnteriorAoMembro(DadoCandidato membro, string ponto, CatalogoDeDados catalogo) =>
        TipoFaseCatalogo.EhDoVocabulario(ponto) && ValidadorRegrasPadrao.Precede(ponto, membro.PontoResolucao, catalogo.Precedencias)
            ? (DadoCandidatoErrorCodes.PontoResolucaoAnteriorADependencia,
                $"O agregado resolve em {ponto}, antes de '{membro.Codigo}', que só é conhecido em {membro.PontoResolucao}.")
            : null;
}
