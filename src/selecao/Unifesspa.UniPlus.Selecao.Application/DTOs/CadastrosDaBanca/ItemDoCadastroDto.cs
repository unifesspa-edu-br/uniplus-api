namespace Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;

using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Um documento da pessoa candidata ou de uma pessoa da família que a banca analisa ou só confere, entregue ou não.</summary>
public sealed record ItemDoCadastroDto
{
    /// <summary>
    /// O identificador que o parecer recebe para decidir o documento. Ausente quando não há o que esta banca decida: o documento não foi
    /// entregue e não é cobrado, ainda não se sabe se a pessoa passa pela etapa, ou o documento não é da etapa da banca.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? ItemId { get; init; }

    /// <summary>Se o documento tem prazo de emissão: o parecer que aceita o documento entregue informa a data de emissão dele.</summary>
    public bool PedeDataDeEmissao { get; init; }

    /// <summary>Se o documento precisa estar válido: o parecer que aceita o documento entregue informa a data de vencimento dele.</summary>
    public bool PedeDataDeVencimento { get; init; }

    /// <summary>A exigência de documento do edital que a chamada segue.</summary>
    public required ExigenciaDoItemDto Exigencia { get; init; }

    /// <summary>A pessoa a quem o documento se refere; ausente quando a exigência não se repete por pessoa.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PessoaDoItemDto? Pessoa { get; init; }

    /// <summary>O código do formulário em que o documento é enviado.</summary>
    public required string FormularioCodigo { get; init; }

    /// <summary>
    /// Os formatos de arquivo que a exigência publicada aceita neste documento, pelo código: `PDF`, `JPEG` e `PNG`. A lista vazia quer
    /// dizer que não há restrição: o documento pode vir em qualquer formato que o sistema recebe.
    /// </summary>
    public required IReadOnlyList<string> FormatosAceitos { get; init; }

    /// <summary>Se o edital declara o documento obrigatório.</summary>
    public required bool Obrigatoria { get; init; }

    /// <summary>Se outro documento já cumpriu o mesmo grupo de comprovação, e este não é mais necessário.</summary>
    public required bool Dispensada { get; init; }

    /// <summary>
    /// Se ainda não se sabe se a exigência vale para a pessoa, por faltar resposta, por depender de fase posterior ou por não se saber se
    /// ela passa pela etapa.
    /// </summary>
    public required bool Indefinida { get; init; }

    /// <summary>
    /// Se não se sabe se a exigência vale para a pessoa porque o vínculo ativo de graduação dela na Unifesspa não foi verificado até o
    /// envio. Não quer dizer que ela não tenha vínculo.
    /// </summary>
    public bool VinculoNaoVerificado { get; init; }

    /// <summary>
    /// Se a banca só confere se o documento é o pedido: ele é da habilitação, ou a pré-análise o confere, e não é da etapa desta banca. O item
    /// vem sem identificador e não é preciso para concluir o parecer.
    /// </summary>
    public required bool SoParaConferir { get; init; }

    /// <summary>
    /// O que a pessoa declarou e o documento precisa comprovar, para comparar com ele, entregue ou não. O dado sem `valor` e com `semAcesso`
    /// falso não foi informado. Ausente quando o edital não declara dado para o documento ou quando ainda não se sabe se a pessoa passa pela
    /// etapa.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<DadoAnalisadoDto>? DadosComprovados { get; init; }

    /// <summary>A entrega do documento.</summary>
    public required CodigoComRotulo<SituacaoDaEntrega> Situacao { get; init; }

    /// <summary>Os arquivos verificados; ausente quando o documento não foi entregue ou quem consulta não pode abri-lo.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<ArquivoDoItemDto>? Arquivos { get; init; }

    /// <summary>O envio de onde o documento veio; ausente quando ele não foi entregue ou quem consulta não pode abri-lo.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public EnvioDoItemDto? Envio { get; init; }

    /// <summary>
    /// Os pedidos de reenvio entregues à pessoa sobre o documento, do mais recente ao mais antigo. Só os da própria pré-análise ou da que o
    /// edital liga a esta análise.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<PedidoDeReenvioDoItemDto>? PedidosDeReenvio { get; init; }

    /// <summary>
    /// Se a pessoa trocou o arquivo deste documento depois de um pedido de reenvio, feito nele ou em outro documento que usa o mesmo arquivo.
    /// Só conta o pedido feito em documento que quem consulta pode abrir. Um novo pedido no mesmo documento substitui o anterior: a marca
    /// volta a falso até a pessoa trocar o arquivo outra vez. Falso também quando quem consulta não pode abrir este documento.
    /// </summary>
    public bool ArquivoReenviado { get; init; }
}

/// <param name="Id">O identificador da exigência.</param>
/// <param name="Nome">O nome do tipo de documento pedido.</param>
public sealed record ExigenciaDoItemDto(Guid Id, string Nome);

/// <param name="OcorrenciaId">A referência da pessoa no formulário.</param>
/// <param name="Rotulo">Como a pessoa é identificada na ordem em que foi informada, como «Integrante 1».</param>
public sealed record PessoaDoItemDto(string OcorrenciaId, string Rotulo)
{
    // A impressão padrão do registro levaria o nome e o CPF aos logs.
    public override string ToString() => nameof(PessoaDoItemDto);

    /// <summary>O código do grupo do formulário em que a pessoa foi informada; a referência dela só é única dentro do grupo.</summary>
    public required string GrupoCodigo { get; init; }

    /// <summary>
    /// O nome da pessoa da família. Só aparece nos documentos, na análise documental e na pré-análise documental; ausente quando não foi
    /// informado e quando a pessoa é a própria candidata, cujos nomes estão no cadastro.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Nome { get; init; }

    /// <summary>O CPF da pessoa da família: completo no cadastro e mascarado no conteúdo do recurso. Ausente nos mesmos casos do nome.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Cpf { get; init; }
}

/// <param name="ArquivoId">O identificador do arquivo.</param>
/// <param name="Rotulo">O nome com que a pessoa candidata também vê o arquivo, como «Arquivo 1».</param>
/// <param name="Formato">O formato que a verificação encontrou.</param>
/// <param name="TamanhoBytes">O tamanho do arquivo, em bytes.</param>
public sealed record ArquivoDoItemDto(Guid ArquivoId, string Rotulo, CodigoComRotulo<FormatoPermitido> Formato, long TamanhoBytes);

/// <param name="EnviadoEm">
/// Quando foi o último envio do formulário que trouxe o documento, que pode ser o da inscrição ou o de uma convocação anterior.
/// </param>
public sealed record EnvioDoItemDto(DateTimeOffset EnviadoEm);

public sealed record PedidoDeReenvioDoItemDto(
    Guid ItemDoPedidoId,
    MotivoEntregueDto Motivo,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Explicacao,
    DateTimeOffset PedidoEm,
    CodigoComRotulo<SituacaoDoPedidoDeReenvio> Situacao)
{
    // O motivo e a explicação são dado protegido: a impressão padrão do registro os levaria aos logs.
    public override string ToString() => nameof(PedidoDeReenvioDoItemDto);
}
