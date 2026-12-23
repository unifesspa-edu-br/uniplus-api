namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Readers;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

public sealed class LeitorDosEnviosDasInscricoesTests
{
    private static readonly Guid Inscricao = Guid.CreateVersion7();

    [Fact(DisplayName = "Entram os formulários enviados na inscrição e em cada convocação, e nem o rascunho nem o do recurso")]
    public void Enviados_SoOsDaInscricaoEDasConvocacoes()
    {
        PreenchimentoDoFormularioRecord daInscricao = Preenchimento();
        PreenchimentoDoFormularioRecord daPrimeira = Preenchimento(convocacao: Guid.CreateVersion7());
        PreenchimentoDoFormularioRecord daSegunda = Preenchimento(convocacao: Guid.CreateVersion7());
        PreenchimentoDoFormularioRecord[] demais =
        [
            Preenchimento(convocacao: Guid.CreateVersion7(), situacao: SituacaoDoPreenchimento.Rascunho),
            Preenchimento(recurso: Guid.CreateVersion7()),
            Preenchimento(motivo: MotivoDoPreenchimento.CorrecaoPedida),
            Preenchimento(inscricao: Guid.CreateVersion7()),
        ];

        LeitorDosEnviosDasInscricoes.Enviados(new[] { daInscricao, daPrimeira, daSegunda }.Concat(demais).AsQueryable(), [Inscricao])
            .Should().Equal(daInscricao, daPrimeira, daSegunda);
    }

    private static PreenchimentoDoFormularioRecord Preenchimento(Guid? inscricao = null, Guid? convocacao = null, Guid? recurso = null,
        SituacaoDoPreenchimento situacao = SituacaoDoPreenchimento.Enviado, MotivoDoPreenchimento motivo = MotivoDoPreenchimento.Formulario) => new()
        {
            Id = Guid.CreateVersion7(),
            InscricaoId = inscricao ?? Inscricao,
            ConvocacaoId = convocacao,
            RecursoId = recurso,
            Situacao = situacao,
            Motivo = motivo,
            FormularioCodigo = "HABILITACAO",
        };
}
