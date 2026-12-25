namespace Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

/// <summary>Uma resposta avulsa ao formulário de inscrição, ainda sem valor, e o preenchimento em rascunho que a contém.</summary>
internal static class RespostaDaInscricaoDeTeste
{
    internal static RespostaDaInscricaoRecord Informada(
        Guid inscricaoId, Guid preenchimentoId, string dado, TipoDoValorDeResposta tipo) => new()
        {
            Id = Guid.CreateVersion7(),
            InscricaoId = inscricaoId,
            PreenchimentoId = preenchimentoId,
            DadoCodigo = dado,
            Origem = OrigemDaResposta.Informada,
            Tipo = tipo,
        };

    internal static PreenchimentoDoFormularioRecord Preenchimento(Guid id, Guid inscricaoId, Guid versaoId) => new()
    {
        Id = id,
        InscricaoId = inscricaoId,
        FormularioCodigo = "INSCRICAO",
        FaseChave = "INSCRICAO",
        VersaoConfiguracaoId = versaoId,
        Motivo = MotivoDoPreenchimento.Formulario,
        Situacao = SituacaoDoPreenchimento.Rascunho,
        CreatedAt = DateTimeOffset.UnixEpoch,
    };
}
