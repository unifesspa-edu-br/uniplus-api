namespace Unifesspa.UniPlus.Configuracao.Application.Commands.ProtecaoDoCatalogo;

using System.Net;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

/// <summary>
/// Monta os e-mails do circuito de aprovação da proteção de dados do catálogo de tipos de documento e de dados do
/// candidato para os Representantes do controlador, que têm a permissão de aprovar, e para os Gestores de proteção de dados, que
/// têm a de se manifestar. Os textos nomeiam o papel, no masculino genérico (UNI-REQ-0360). Os handlers devolvem o resultado
/// como mensagens de saída, que entram no outbox junto da gravação.
/// </summary>
/// <remarks>
/// O corpo traz só o que o próprio cadastro do item declara — quantidades, cadastro, nome e código do item,
/// classificação —, nunca nome de pessoa nem justificativa: quem agiu fica registrado no item, que só quem tem acesso
/// abre.
/// </remarks>
internal static class AvisosDaProtecaoDoCatalogo
{
    internal const string FinalidadeDaSolicitacao = "catalogo.protecao.solicitacao";
    internal const string FinalidadeDaManifestacao = "catalogo.protecao.solicitacao.manifestacao";
    internal const string FinalidadeDoAceite = "catalogo.protecao.aceite";

    /// <summary>O aviso da solicitação a quem decide: os Representantes do controlador (UNI-REQ-0205).</summary>
    public static IReadOnlyList<EnviarEmail> DaSolicitacao(IReadOnlyList<string> destinatarios, int tiposDeDocumento, int dados)
    {
        string abertura =
            $"Há itens do catálogo de tipos de documento e de dados do candidato aguardando a decisão do Representante do controlador sobre a proteção de dados: {Itens(tiposDeDocumento, dados)}.";
        const string chamada =
            "Abra no Uni+ a área de proteção de dados do catálogo de tipos de documento e de dados do candidato para aprovar, recomendar ajuste ou devolver cada um.";

        return Montar(
            destinatarios,
            "Itens do catálogo de tipos de documento e de dados do candidato aguardam a decisão do Representante do controlador",
            $"{abertura}\n\n{chamada}",
            $"<p>{WebUtility.HtmlEncode(abertura)}</p><p>{chamada}</p>",
            FinalidadeDaSolicitacao);
    }

    /// <summary>
    /// O aviso da solicitação aos Gestores de proteção de dados, que têm a permissão de se manifestar (UNI-REQ-0373): a
    /// manifestação técnica é opcional e não decide.
    /// </summary>
    public static IReadOnlyList<EnviarEmail> DaSolicitacaoParaManifestacao(IReadOnlyList<string> destinatarios, int tiposDeDocumento, int dados)
    {
        string abertura =
            $"Há itens do catálogo de tipos de documento e de dados do candidato com a decisão do Representante do controlador solicitada: {Itens(tiposDeDocumento, dados)}.";
        const string chamada =
            "Abra no Uni+ a área de proteção de dados do catálogo de tipos de documento e de dados do candidato se quiser registrar manifestação técnica sobre cada um; a decisão cabe ao Representante do controlador.";

        return Montar(
            destinatarios,
            "Itens do catálogo de tipos de documento e de dados do candidato abertos à manifestação do Gestor de proteção de dados",
            $"{abertura}\n\n{chamada}",
            $"<p>{WebUtility.HtmlEncode(abertura)}</p><p>{chamada}</p>",
            FinalidadeDaManifestacao);
    }

    /// <summary>O aviso do aceite da recomendação aos Representantes do controlador (UNI-REQ-0205).</summary>
    public static IReadOnlyList<EnviarEmail> DoAceite(
        IReadOnlyList<string> destinatarios, string cadastro, string nome, string codigo, ClassificacaoDeProtecao classificacao)
    {
        string aviso = $"A recomendação do Representante do controlador foi aceita: o {cadastro} {nome} ({codigo}) está aprovado como {Rotulo(classificacao)}.";

        return Montar(
            destinatarios,
            "Recomendação do Representante do controlador aceita no catálogo de tipos de documento e de dados do candidato",
            aviso,
            $"<p>{WebUtility.HtmlEncode(aviso)}</p>",
            FinalidadeDoAceite);
    }

    private static IReadOnlyList<EnviarEmail> Montar(
        IReadOnlyList<string> destinatarios, string assunto, string corpoEmTexto, string corpoEmHtml, string finalidade) =>
        [.. destinatarios
            .Select(Email.Criar)
            .Where(email => email.IsSuccess)
            .Select(email => EnviarEmail.Para(email.Value!, assunto, corpoEmTexto, corpoEmHtml, finalidade))];

    private static string Itens(int tiposDeDocumento, int dados) =>
        string.Join(" e ", new[]
        {
            tiposDeDocumento > 0 ? Quantidade(tiposDeDocumento, "tipo de documento", "tipos de documento") : null,
            dados > 0 ? Quantidade(dados, "dado", "dados") : null,
        }.OfType<string>());

    private static string Quantidade(int quantidade, string singular, string plural) =>
        quantidade == 1 ? $"1 {singular}" : $"{quantidade} {plural}";

    private static string Rotulo(ClassificacaoDeProtecao classificacao) => classificacao switch
    {
        ClassificacaoDeProtecao.Publico => "público",
        ClassificacaoDeProtecao.Interno => "interno",
        ClassificacaoDeProtecao.Pessoal => "pessoal",
        ClassificacaoDeProtecao.Identificador => "identificador",
        ClassificacaoDeProtecao.Sensivel => "sensível",
        _ => throw new ArgumentOutOfRangeException(nameof(classificacao), classificacao, "Classificação fora do domínio fechado."),
    };
}
