namespace Unifesspa.UniPlus.Autorizacao.Domain.Entities;

using Unifesspa.UniPlus.Autorizacao.Domain.Errors;
using Unifesspa.UniPlus.Autorizacao.Domain.Interfaces;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// A criação do pedido de concessão: confere o perfil, o escopo, a justificativa, a validade e o beneficiário, acumulando toda
/// violação independente num só conjunto de erros (ADR-0125), e só então cria o pedido. Que a unidade exista, que o Termo de
/// Confidencialidade e Responsabilidade e os papéis estejam em ordem e que o pedido ativo igual não exista são conferências de quem lê o
/// banco, que somam as recusas delas às desta criação; o índice único continua valendo contra a corrida. O termo se fixa em
/// seguida, por <see cref="PedidoDeConcessao.FixarTermo"/>.
/// </summary>
public static class CriacaoDoPedido
{
    private const string CampoDoPerfil = "perfilId";

    /// <param name="partes">Quem pede e a quem o pedido se destina.</param>
    /// <param name="declaracao">Justificativa, validade sugerida e intenção de anexar documento; os perfis de gestor de acessos e de Representante do controlador não admitem prazo.</param>
    public static ResultadoDaCriacaoDoPedido Criar(
        PartesDoPedido partes,
        Perfil perfil,
        EscopoDaConcessao escopo,
        DeclaracaoDoPedido declaracao,
        IDominiosInstitucionais dominios,
        ICatalogoDePermissoesConsultavel catalogo,
        DateTimeOffset instante)
    {
        ArgumentNullException.ThrowIfNull(partes);
        ArgumentNullException.ThrowIfNull(perfil);
        ArgumentNullException.ThrowIfNull(escopo);
        ArgumentNullException.ThrowIfNull(declaracao);
        ArgumentNullException.ThrowIfNull(dominios);
        ArgumentNullException.ThrowIfNull(catalogo);

        DomainError? recusa = partes.RecusaDoSolicitante(dominios);
        (List<FieldError> erros, string? justificativa) = ValidarCampos(perfil, escopo, catalogo, declaracao, instante);
        BeneficiarioIndicado beneficiario = partes.ResolverBeneficiario(dominios, erros);

        return recusa is not null ? ResultadoDaCriacaoDoPedido.SolicitanteRecusado(recusa)
            : erros.Count > 0 ? ResultadoDaCriacaoDoPedido.Recusado(erros, beneficiario.Email, !ErrosDoPerfil(perfil).Any())
            : PedidoCriado(partes, beneficiario, perfil, escopo, declaracao.Consolidada(justificativa!, perfil), instante);
    }

    private static ResultadoDaCriacaoDoPedido PedidoCriado(
        PartesDoPedido partes, BeneficiarioIndicado beneficiario, Perfil perfil, EscopoDaConcessao escopo, DeclaracaoDoPedido declaracao, DateTimeOffset instante) =>
        ResultadoDaCriacaoDoPedido.Criado(
            new PedidoDeConcessao(partes.Solicitante, beneficiario, perfil, escopo, declaracao, instante), beneficiario.Email!);

    /// <summary>
    /// A recusa do pedido sem perfil: o perfil ausente é obrigatório, e as conferências que não dependem do perfil
    /// (justificativa, data de validade já vencida e beneficiário) seguem, na mesma resposta. As que dependem dele
    /// (escopo e se o perfil admite prazo) ficam de fora.
    /// </summary>
    public static ResultadoDaCriacaoDoPedido RecusarSemPerfil(
        PartesDoPedido partes, DeclaracaoDoPedido declaracao, IDominiosInstitucionais dominios, DateTimeOffset instante) =>
        RecusarPerfil(
            partes, declaracao, dominios, instante, new DomainError(CodigosDeValidacao.Obrigatorio, "Informe o perfil de acesso."));

    /// <summary>
    /// A recusa do pedido cujo perfil informado não existe: a recusa do perfil abre a lista, e as demais conferências que
    /// não dependem do perfil seguem, como no pedido sem perfil.
    /// </summary>
    /// <param name="naoEncontrado">A recusa do perfil inexistente, com o código e a mensagem de quem o procurou.</param>
    public static ResultadoDaCriacaoDoPedido RecusarPerfilInexistente(
        PartesDoPedido partes, DeclaracaoDoPedido declaracao, IDominiosInstitucionais dominios, DateTimeOffset instante, DomainError naoEncontrado)
    {
        ArgumentNullException.ThrowIfNull(naoEncontrado);

        return RecusarPerfil(partes, declaracao, dominios, instante, naoEncontrado);
    }

    private static ResultadoDaCriacaoDoPedido RecusarPerfil(
        PartesDoPedido partes, DeclaracaoDoPedido declaracao, IDominiosInstitucionais dominios, DateTimeOffset instante, DomainError recusaDoPerfil)
    {
        ArgumentNullException.ThrowIfNull(partes);
        ArgumentNullException.ThrowIfNull(declaracao);
        ArgumentNullException.ThrowIfNull(dominios);

        List<FieldError> erros = [new(CampoDoPerfil, recusaDoPerfil)];
        erros.AddRange(ErrosDaJustificativa(declaracao));
        ValidadeDoPedido.ConferirSeVencida(declaracao.ValidaAteSugerida, instante, "validaAteSugerida", erros);
        BeneficiarioIndicado beneficiario = partes.ResolverBeneficiario(dominios, erros);

        return partes.RecusaDoSolicitante(dominios) is { } recusa
            ? ResultadoDaCriacaoDoPedido.SolicitanteRecusado(recusa)
            : ResultadoDaCriacaoDoPedido.Recusado(erros, beneficiario.Email, perfilAceito: false);
    }

    private static (List<FieldError> Erros, string? Justificativa) ValidarCampos(
        Perfil perfil, EscopoDaConcessao escopo, ICatalogoDePermissoesConsultavel catalogo, DeclaracaoDoPedido declaracao, DateTimeOffset instante)
    {
        List<FieldError> erros = [.. ErrosDoPerfil(perfil), .. ErrosDoEscopo(perfil, escopo, catalogo)];
        string? normalizada = TextoLivre.Normalizar(declaracao.Justificativa, DeclaracaoDoPedido.JustificativaMinLength, DeclaracaoDoPedido.JustificativaMaxLength);

        if (normalizada is null)
        {
            erros.Add(JustificativaInvalida());
        }

        ValidadeDoPedido.Conferir(declaracao.ValidaAteSugerida, perfil.AdmitePrazo, instante, "validaAteSugerida", erros);

        return (erros, normalizada);
    }

    private static IEnumerable<FieldError> ErrosDaJustificativa(DeclaracaoDoPedido declaracao) =>
        TextoLivre.Normalizar(declaracao.Justificativa, DeclaracaoDoPedido.JustificativaMinLength, DeclaracaoDoPedido.JustificativaMaxLength) is null
            ? [JustificativaInvalida()]
            : [];

    private static FieldError JustificativaInvalida() => new("justificativa", new DomainError(
        PedidoErrorCodes.JustificativaInvalida,
        $"A justificativa é obrigatória e deve ter entre {DeclaracaoDoPedido.JustificativaMinLength} e {DeclaracaoDoPedido.JustificativaMaxLength} caracteres."));

    private static IEnumerable<FieldError> ErrosDoPerfil(Perfil perfil)
    {
        if (!perfil.Ativo)
        {
            yield return new(CampoDoPerfil, new DomainError(
                PedidoErrorCodes.PerfilInativo,
                "O perfil de acesso está desativado e não aceita pedido novo."));
        }

        if (!perfil.TemComposicaoEmVigor)
        {
            yield return new(CampoDoPerfil, new DomainError(
                PedidoErrorCodes.PerfilSemVersaoEmVigor,
                "O perfil de acesso não tem versão em vigor e não aceita pedido."));
        }
    }

    private static IEnumerable<FieldError> ErrosDoEscopo(Perfil perfil, EscopoDaConcessao escopo, ICatalogoDePermissoesConsultavel catalogo)
    {
        string? incoerencia = Concessao.ConferirEscopo(perfil, escopo, catalogo);
        if (incoerencia is not null)
        {
            yield return new("escopo", new DomainError(PedidoErrorCodes.EscopoInvalido, incoerencia));
        }
    }
}
