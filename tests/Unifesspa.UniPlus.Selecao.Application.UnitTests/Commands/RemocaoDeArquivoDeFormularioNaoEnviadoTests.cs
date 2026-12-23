namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class RemocaoDeArquivoDeFormularioNaoEnviadoTests
{
    [Fact]
    public async Task InscricaoEnviada_FormularioNaoEnviado_PermiteRemoverEAgendaLimpeza()
    {
        CenarioDosDocumentosDaInscricaoDeTeste cenario = new();
        Inscricao inscricao = InscricaoEnviadaDeTeste.Enviar(cenario.Rascunho());
        ArquivoDaApresentacao arquivo = cenario.ArquivoPendente(inscricao);
        arquivo.Confirmar("\"etag\"", DivulgacaoDeTeste.Relogio).IsSuccess.Should().BeTrue();
        DocumentosEnviadosDaInscricao leitura = new(cenario.Documentos, cenario.Correcoes, cenario.ResolverPermissao());
        ArquivosDaInscricao arquivos = await leitura.CarregarParaOCandidatoAsync(inscricao, null, DivulgacaoDeTeste.DentroDoPeriodo, CancellationToken.None);
        arquivos.ParaOCandidato().Single().Acoes.PodeRemover.Should().BeTrue();
        (await cenario.Remover(arquivo.Id)).IsSuccess.Should().BeTrue();
        await cenario.Documentos.Received(1).RemoverArquivoAsync(arquivo, Arg.Any<CancellationToken>());
        await cenario.ArquivosAApagar.Received(1).AgendarLimpezaAsync(arquivo.ChaveDefinitivaPrevista, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }
}
