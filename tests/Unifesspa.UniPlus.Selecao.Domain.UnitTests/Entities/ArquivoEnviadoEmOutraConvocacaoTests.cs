namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ArquivoEnviadoEmOutraConvocacaoTests
{
    private const string Formulario = "HABILITACAO";

    private static readonly Guid Esta = Guid.CreateVersion7();

    private static readonly Guid Outra = Guid.CreateVersion7();

    [Fact(DisplayName = "O formulário que só outra convocação enviou não tem os arquivos alterados por esta")]
    public void EnviadoSoPorOutra_Recusa() =>
        Recusa(Enviado(Outra), Rascunho(Esta)).Should().Be(PreenchimentoDaConvocacaoErrorCodes.EnviadoEmOutraConvocacao);

    [Fact(DisplayName = "A convocação que enviou o formulário altera os arquivos dele, ainda que outra também o tenha enviado")]
    public void EnviadoPorEsta_Aceita() => Recusa(Enviado(Outra), Enviado(Esta)).Should().BeNull();

    [Fact(DisplayName = "Sem envio do formulário, os arquivos se alteram, qualquer que seja o rascunho guardado")]
    public void SemEnvio_Aceita() =>
        Recusa(Rascunho(Outra), Enviado(Outra, "OUTRO_FORMULARIO")).Should().BeNull();

    private static string? Recusa(params SituacaoDoPreenchimentoDaConvocacao[] situacoes) =>
        ArquivoEnviadoEmOutraConvocacao.RecusaDaAlteracao(Esta, Formulario, situacoes)?.Code;

    private static SituacaoDoPreenchimentoDaConvocacao Enviado(Guid convocacao, string formulario = Formulario) =>
        new(convocacao, formulario, SituacaoDoPreenchimento.Enviado, DateTimeOffset.UnixEpoch);

    private static SituacaoDoPreenchimentoDaConvocacao Rascunho(Guid convocacao) =>
        new(convocacao, Formulario, SituacaoDoPreenchimento.Rascunho, null);
}
