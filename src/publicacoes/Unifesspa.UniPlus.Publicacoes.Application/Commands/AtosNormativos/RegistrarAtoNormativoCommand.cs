namespace Unifesspa.UniPlus.Publicacoes.Application.Commands.AtosNormativos;

using System.ComponentModel;
using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Contracts;
using Unifesspa.UniPlus.Publicacoes.Domain.Entities;
using Unifesspa.UniPlus.Publicacoes.Domain.ValueObjects;

/// <summary>
/// Registra um ato publicado. <paramref name="DataDoAto"/> é a data que o documento declara e não
/// escolhe o tipo: ele é resolvido no catálogo vigente no dia civil da publicação, no fuso institucional,
/// e seus atributos de consequência (<c>congela_configuracao</c>, <c>efeito_irreversivel</c>) são
/// copiados por valor server-side — o cliente não os informa, então não há como divergirem
/// do catálogo.
/// </summary>
/// <remarks>
/// <para><see cref="Numero"/> é opcional e vem depois dos obrigatórios porque o valor padrão exige essa posição; o corpo JSON não depende da ordem.</para>
/// <para><see cref="Ano"/> e <see cref="DataDoAto"/> são anuláveis sem valor padrão: ausentes ou nulos são recusados com 422, em
/// vez de virarem a faixa do ano zero ou a data 01/01/0001.</para>
/// <para>O par <see cref="VersaoDoObjetoId"/>/<see cref="VersaoDoObjetoHash"/> é
/// recebido por valor, completo ou ausente: Publicações não resolve a
/// versão do objeto — ela vive no módulo dono do objeto e chega já resolvida.</para>
/// <para>O par <see cref="AtoRetificadoId"/>/<see cref="MotivoRetificacao"/> torna
/// o registro uma retificação (ADR-0103), quando presente — simétrico (um existe
/// se e somente se o outro existe). É o mesmo comando de publicar: retificar é
/// publicar um ato que emenda outro.</para>
/// <para><see cref="AtoId"/> é o id que o DOMÍNIO que publica decidiu para o ato, quando
/// o registro chega pela porta de escrita (ADR-0170) — é o que lhe permite referenciar o ato
/// por valor antes de ele existir. Fica FORA do wire HTTP (<c>JsonIgnore</c>): quem publica pelo endpoint é o
/// operador em Publicações, não há domínio remoto a quem o id pertença, e aceitá-lo do
/// cliente deixaria forjar a identidade de um ato. Ausente, Publicações o gera.</para>
/// <para><see cref="PublicadoEm"/> é o instante da divulgação que o sistema leu uma só vez antes de
/// chamar Publicações, e que o registro pela porta de escrita traz da operação que o decidiu. Fica FORA
/// do wire (<c>JsonIgnore</c>): quem publica pelo endpoint não o informa, e o handler lê o relógio
/// quando ele está ausente. Publicações o guarda e nunca o define por conta própria.</para>
/// <para><see cref="Vinculos"/> liga o ato às entidades de que ele trata (ADR-0105).
/// É o domínio quem os informa — <c>Selecao</c> ao publicar um edital, <c>Ingresso</c>
/// ao convocar uma chamada —, e Publicações os guarda sem interpretar. Ausente ou vazio
/// num ato que não trata de objeto algum, o que é legítimo.</para>
/// <para><see cref="Anexos"/> são os arquivos que acompanham o documento principal, cada um
/// com o hash do seu conteúdo — o hash do principal não prova os anexos. A ordem enviada é
/// a ordem devolvida na leitura. Ausente ou vazio num ato sem anexos.</para>
/// <para>Uma retificação <b>herda</b> os vínculos do ato que emenda, e não precisa
/// repeti-los: quem emenda um ato trata do mesmo objeto que ele, e uma retificação que
/// não os herdasse sumiria da consulta do certame — que passaria a exibir a versão
/// superada, escondendo a que a emenda. Declarar entidades novas continua permitido: o
/// ato retificador pode passar a tratar de objeto que o retificado não declarava.</para>
/// <para><see cref="ChegouPeloDominioDono"/> marca o registro que chega pela porta de escrita
/// do domínio dono do objeto, o único que traz o arquivo do documento guardado. Fica FORA do
/// wire (<c>JsonIgnore</c>) e vale <c>false</c> por padrão: todo outro chamador, o endpoint e
/// qualquer um futuro, cai na recusa do ato que trata de objeto cujos atos pertencem ao seu
/// domínio.</para>
/// </remarks>
public sealed record RegistrarAtoNormativoCommand(
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")] string? Orgao,
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")] string? Serie,
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422). Deve ser maior que zero.")]
    int? Ano,
    [property: ObrigatorioNoContrato, NoFormatoDoCodigo(TipoAtoPublicado.TamanhoMaximoDoCodigo), Description("Obrigatório; ausente ou nulo é recusado (422).")] string? TipoCodigo,
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422). É a data que o documento declara.")]
    DateOnly? DataDoAto,
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")] string? DocumentoHash,
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")] string? Assinante,
    string? Numero = null,
    Guid? VersaoDoObjetoId = null,
    string? VersaoDoObjetoHash = null,
    Guid? AtoRetificadoId = null,
    string? MotivoRetificacao = null,
    IReadOnlyList<VinculoEntidadeInput>? Vinculos = null,
    IReadOnlyList<AnexoDoAtoInput>? Anexos = null,
    [property: JsonIgnore] Guid? AtoId = null,
    [property: JsonIgnore] AtributosDoTipoAto? AtributosDoTipo = null,
    [property: JsonIgnore] bool ChegouPeloDominioDono = false,
    [property: JsonIgnore] DateTimeOffset? PublicadoEm = null) : ICommand<Result<RegistrarAtoNormativoResult>>;

/// <summary>
/// Entidade de outro domínio a que o ato se liga. O par é <b>opaco</b> para
/// Publicações: <paramref name="EntidadeTipo"/> não tem lista de valores permitidos
/// (só forma canônica UPPER_SNAKE), e <paramref name="EntidadeId"/> não tem chave
/// estrangeira — o módulo não conhece, e não deve conhecer, o que há do outro lado.
/// </summary>
public sealed record VinculoEntidadeInput(
    [property: ObrigatorioNoContrato, NoFormatoDoCodigo(TipoDaEntidadeVinculada.TamanhoMaximo), Description("Obrigatório; ausente ou nulo é recusado (422).")] string? EntidadeTipo,
    Guid EntidadeId);

/// <summary>
/// Arquivo anexo ao documento principal do ato: nome, tipo de mídia e hash SHA-256
/// (hexadecimal minúsculo) do conteúdo.
/// </summary>
public sealed record AnexoDoAtoInput(
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")] string? Nome,
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")] string? TipoMidia,
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")] string? Hash);
