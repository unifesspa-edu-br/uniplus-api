namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OcupacaoDasVagas;

/// <summary>A vaga que uma pessoa ocupou, num cálculo registrado. A vaga foi remanejada quando as duas modalidades diferem.</summary>
public sealed class ClassificadoNaVaga
{
    public Guid CalculoId { get; private init; }
    public Guid InscricaoId { get; private init; }
    public Guid OfertaCursoOrigemId { get; private init; }

    /// <summary>A modalidade a que a vaga pertence no quadro de vagas.</summary>
    public string ModalidadeDaVaga { get; private init; } = null!;

    /// <summary>A modalidade pela qual a pessoa ocupou a vaga.</summary>
    public string ModalidadeUtilizada { get; private init; } = null!;

    /// <summary>A ordem em que a vaga foi preenchida na oferta, a partir de 1.</summary>
    public int OrdemDoPreenchimento { get; private init; }

    private ClassificadoNaVaga()
    {
    }

    internal static ClassificadoNaVaga Registrar(ParticipacaoNoCalculo participacao, VagaPreenchida vaga)
    {
        ArgumentNullException.ThrowIfNull(participacao);
        ArgumentNullException.ThrowIfNull(vaga);
        return new()
        {
            CalculoId = participacao.CalculoId,
            InscricaoId = participacao.InscricaoId,
            OfertaCursoOrigemId = participacao.OfertaCursoOrigemId,
            ModalidadeDaVaga = vaga.ModalidadeDaVaga,
            ModalidadeUtilizada = vaga.ModalidadeUtilizada,
            OrdemDoPreenchimento = vaga.OrdemDePreenchimento,
        };
    }
}
