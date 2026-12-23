namespace Unifesspa.UniPlus.Ingresso.Application.DTOs.Administrativos;

using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Ingresso.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.Enums;

/// <summary>
/// Uma pessoa da lista que a unidade confere antes de publicar. Cada campo sai pela permissão da sua classe; o que quem
/// consulta não pode ver não vem, sem indicação de que foi omitido (ADR-0153).
/// </summary>
public sealed record ConvocadoDaPropostaDto
{
    /// <summary>O número da inscrição.</summary>
    [ProtegidoComo(ClassificacaoDeProtecao.Interno, Fonte = "selecao.inscricoes.numero_inscricao")]
    public required string NumeroInscricao { get; init; }

    /// <summary>O nome de exibição da pessoa.</summary>
    // Sem a coluna de origem: ela é Sensível porque guarda qualquer resposta cifrada, e o nome sai completo, sem
    // transformação que declarar. A classe é a do próprio dado.
    [ProtegidoComo(ClassificacaoDeProtecao.Identificador)]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Nome { get; init; }

    /// <summary>O CPF no padrão <c>***.999.999-**</c>. O completo não sai nem se revela nesta consulta.</summary>
    [ProtegidoComo(
        ClassificacaoDeProtecao.Identificador,
        Fonte = "selecao.respostas_da_inscricao.valor_cifrado",
        Transformacao = TransformacoesDeProtecao.MascaraDoCpf)]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CpfMascarado { get; init; }

    /// <summary>A nota final publicada, com ponto e as casas decimais do edital, como <c>800.50</c>.</summary>
    [ProtegidoComo(ClassificacaoDeProtecao.Pessoal)]
    public required string NotaFinal { get; init; }

    /// <summary>A posição da pessoa entre todas as classificadas no curso.</summary>
    [ProtegidoComo(ClassificacaoDeProtecao.Pessoal)]
    public required int OrdemDeClassificacao { get; init; }

    /// <summary>A ordem em que a vaga foi ocupada no curso, que será a posição da convocação.</summary>
    [ProtegidoComo(ClassificacaoDeProtecao.Pessoal)]
    public required int OrdemDePreenchimento { get; init; }

    /// <summary>A modalidade em que a pessoa foi classificada e será convocada.</summary>
    [ProtegidoComo(ClassificacaoDeProtecao.Interno)]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ModalidadeDaPropostaDto? ModalidadeDaConvocacao { get; init; }

    /// <summary>A modalidade da vaga no quadro; difere da modalidade da convocação quando a vaga foi remanejada.</summary>
    [ProtegidoComo(ClassificacaoDeProtecao.Interno)]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ModalidadeDaPropostaDto? ModalidadeDaVaga { get; init; }

    /// <summary>As modalidades em que a pessoa concorria no curso quando o resultado foi calculado.</summary>
    // Sem a coluna de origem: a do comprovante é Sensível, e a modalidade, em si, é dado interno (ADR-0154).
    [ProtegidoComo(ClassificacaoDeProtecao.Interno)]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<ModalidadeDaPropostaDto>? ModalidadesConcorridas { get; init; }

    /// <summary>Se a pessoa é convocada para vaga ou para o cadastro de reserva.</summary>
    [ProtegidoComo(ClassificacaoDeProtecao.Pessoal)]
    public required CodigoComRotulo<TipoDaConvocacao> Tipo { get; init; }

    /// <summary>
    /// Se a pessoa pediu, na inscrição, o Fator de Atenuação das Desigualdades de Acesso (FADA), pela resposta que valia
    /// quando o resultado foi calculado. Não vem quando o processo não tem o acréscimo nem a quem não pode ver os dados
    /// sensíveis.
    /// </summary>
    // Sensível porque o edital pode citar como critério qualquer resposta de sim ou não, inclusive uma sensível.
    [ProtegidoComo(ClassificacaoDeProtecao.Sensivel, Fonte = "selecao.comprovantes_inscricao.respostas")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? SolicitouFada { get; init; }

    public override string ToString() => nameof(ConvocadoDaPropostaDto);
}
