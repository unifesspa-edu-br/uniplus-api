namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O que o comando de publicação declara ao registrar um ato do processo, crie ele versão de
/// configuração ou não.
/// </summary>
/// <param name="AtoId">Identificador do ato, decidido pela Seleção — o mesmo que o registro central recebe.</param>
/// <param name="ProcessoSeletivoId">O processo a que o ato pertence.</param>
/// <param name="TipoCodigo">Código do tipo do ato no catálogo de Publicações.</param>
/// <param name="TipoNome">Nome do tipo, como o catálogo o declarava na conferência.</param>
/// <param name="Numero">Número do ato, quando o tipo o tem.</param>
/// <param name="DataDoAto">Data que o documento declara; não conta para prazo, vigência nem escolha do tipo de ato.</param>
/// <param name="Assinante">Quem assina o ato.</param>
/// <param name="IdentificadorNoEnderecoWebDaUnidadeAdministradora">
/// Identificador no endereço web da unidade administradora da versão vigente divulgada — segmento da chave do documento no acervo.
/// </param>
/// <param name="IdentificadorLegivelDoProcesso">
/// Identificador legível do processo na versão vigente divulgada — segmento da chave do documento no acervo.
/// </param>
/// <param name="DocumentoPrincipalId">
/// O documento a publicar confirmado que é o principal do ato — o do edital, no ato que cria versão.
/// </param>
/// <param name="Anexos">Anexos do ato, na ordem declarada.</param>
/// <param name="PublicacaoDoItem">
/// O item de fase ou de etapa que o ato cumpre, quando é um resultado declarado no edital, com o ciclo
/// que a publicação original abre e a publicação que ela substitui; a correção leva só o item.
/// </param>
/// <param name="AtoCorrigidoId">O ato que este corrige, quando é errata ou retificação.</param>
/// <param name="MotivoDaCorrecao">Motivo da correção; obrigatório com <paramref name="AtoCorrigidoId"/>.</param>
/// <param name="PoliticaDeDivulgacaoConfirmadaPorContaId">
/// ContaId do usuário que confirmou que o documento segue a política de divulgação do certame — pedida
/// na publicação de resultado. Nulo quando a confirmação não foi pedida.
/// </param>
public sealed record NovoAtoDoProcesso(
    Guid AtoId,
    Guid ProcessoSeletivoId,
    string TipoCodigo,
    string TipoNome,
    string? Numero,
    DateOnly DataDoAto,
    string Assinante,
    string IdentificadorNoEnderecoWebDaUnidadeAdministradora,
    string IdentificadorLegivelDoProcesso,
    Guid DocumentoPrincipalId,
    IReadOnlyList<AnexoDeclarado> Anexos,
    PublicacaoDoItemDoEdital? PublicacaoDoItem = null,
    Guid? AtoCorrigidoId = null,
    string? MotivoDaCorrecao = null,
    string? PoliticaDeDivulgacaoConfirmadaPorContaId = null,
    IReadOnlyList<Guid>? PreliminaresDoDefinitivo = null);
