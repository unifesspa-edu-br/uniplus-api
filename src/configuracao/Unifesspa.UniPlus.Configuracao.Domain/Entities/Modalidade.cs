namespace Unifesspa.UniPlus.Configuracao.Domain.Entities;

using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// Modalidade de concorrência — a entidade mais rica do módulo Configuração
/// (UNI-REQ-0011): modela o sistema de cotas da legislação brasileira de ações
/// afirmativas (Lei 12.711/2012, atual. Lei 14.723/2023). Descreve a natureza
/// jurídica da modalidade, como suas vagas se compõem, para onde vagas ociosas
/// remanejam e o que fazer com o candidato quando indeferido. Dado institucional
/// sem PII (LGPD inaplicável).
/// </summary>
public sealed class Modalidade : SoftDeletableEntity, IAuditableEntity
{
    public CodigoModalidade Codigo { get; private set; } = null!;
    /// <summary>Nome da modalidade para apresentação; obrigatório, aparado e único entre as modalidades não excluídas logicamente.</summary>
    public string Nome { get; private set; } = null!;
    public string? Descricao { get; private set; }
    public NaturezaLegal NaturezaLegal { get; private set; }
    public ComposicaoVagas ComposicaoVagas { get; private set; }
    public string? ComposicaoOrigem { get; private set; }
    public RegraRemanejamento? RegraRemanejamento { get; private set; }
    public RemanejamentoParametros RemanejamentoParametros { get; private set; } = RemanejamentoParametros.Vazio;
    /// <summary>
    /// Quem concorre à modalidade: o predicado sobre os dados do candidato que o enquadra nela
    /// (ADR-0144). A ampla concorrência é incondicional, sem cláusula; a cota da lei exige a opção
    /// pelas cotas em toda cláusula, e a ação afirmativa exige não tê-la feito, salvo a reserva de
    /// pessoa com deficiência, que não cita a opção e vale para quem optou pelas cotas (UNI-REQ-0142
    /// e UNI-REQ-0266).
    /// </summary>
    public PredicadoDnf RegraDeAplicabilidade { get; private set; } = null!;
    /// <summary>
    /// O que fazer com o candidato quando a comprovação da reserva é indeferida.
    /// <see langword="null"/> declara que esta modalidade não reclassifica — quem responde
    /// pelo destino é a consequência de indeferimento da exigência documental. Ver
    /// <see cref="Enums.AcaoQuandoIndeferido"/>.
    /// </summary>
    public AcaoQuandoIndeferido? AcaoQuandoIndeferido { get; private set; }
    public string? BaseLegal { get; private set; }

    public string? CreatedBy { get; private set; }
    public string? UpdatedBy { get; private set; }

    // EF Core materialization
    private Modalidade()
    {
    }

    /// <summary>Substitui os campos editáveis quando todos são válidos.</summary>
    public Result Atualizar(DeclaracaoDaModalidade declaracao)
    {
        ArgumentNullException.ThrowIfNull(declaracao);
        Result validacao = ValidacaoDosCamposDaModalidade.ValidarCampos(declaracao);
        if (validacao.IsFailure)
        {
            return validacao;
        }

        Nome = declaracao.Nome!.Trim();
        Descricao = string.IsNullOrWhiteSpace(declaracao.Descricao) ? null : declaracao.Descricao.Trim();
        BaseLegal = string.IsNullOrWhiteSpace(declaracao.BaseLegal) ? null : declaracao.BaseLegal.Trim();
        return Result.Success();
    }
}
