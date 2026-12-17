namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using System.Text;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;

public sealed class ProtecaoDosAssinantesNoRegistroPublicadoTests
{
    private const string RegistroPublicado = """{"cronogramaFases":{"origemCandidatos":"INSCRICAO_PROPRIA","fases":[{"codigo":"INSCRICAO","assinantes":["conta-ficticia-1","conta-ficticia-2"]},{"codigo":"RESULTADO"}]},"nome":"Processo"}""";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Handle_ConformePermissao_ProtegeAssinantes(bool podeConfigurar)
    {
        Guid processoId = Guid.CreateVersion7();
        IProcessoSeletivoRepository processos = CriarRepositorio(processoId, CriarVersao(processoId));
        IVerificadorDeAcesso acesso = Substitute.For<IVerificadorDeAcesso>();
        acesso.PodeAsync(default!, default, default).ReturnsForAnyArgs(podeConfigurar ? ResultadoDoAcesso.Permitido : ResultadoDoAcesso.Negado);
        Result<SnapshotVigenteDto> resultado = await LerSnapshotVigenteQueryHandler.Handle(
            new(processoId, DateTimeOffset.UnixEpoch), processos, acesso, TimeProvider.System, default);
        resultado.IsSuccess.Should().BeTrue();
        ConferirCronograma(resultado.Value!.Configuracao, podeConfigurar);
    }

    private static void ConferirCronograma(JsonNode configuracao, bool podeConfigurar)
    {
        JsonObject fase = configuracao["cronogramaFases"]!["fases"]![0]!.AsObject();
        fase.ContainsKey("assinantes").Should().Be(podeConfigurar);
        if (podeConfigurar)
        {
            fase["assinantes"]!.AsArray().Select(static codigo => codigo!.GetValue<string>())
                .Should().Equal("conta-ficticia-1", "conta-ficticia-2");
        }
        configuracao["cronogramaFases"]!["origemCandidatos"]!.GetValue<string>().Should().Be("INSCRICAO_PROPRIA");
        configuracao["cronogramaFases"]!["fases"]![1]!["codigo"]!.GetValue<string>().Should().Be("RESULTADO");
    }

    private static VersaoConfiguracao CriarVersao(Guid processoId) => VersaoConfiguracao.Abrir(
        processoId, new DocumentoCongelado(Encoding.UTF8.GetBytes(RegistroPublicado), "0.0.63", "canonical-json/sha256@v1", new string('a', 64)),
        Guid.CreateVersion7(), "conta-ficticia-autora", DateTimeOffset.UnixEpoch);

    private static IProcessoSeletivoRepository CriarRepositorio(Guid processoId, VersaoConfiguracao versao)
    {
        IProcessoSeletivoRepository processos = Substitute.For<IProcessoSeletivoRepository>();
        processos.ObterEstadoAsync(processoId, Arg.Any<CancellationToken>()).Returns(new EstadoDoProcesso(Guid.CreateVersion7(), SituacaoDoProcessoSeletivo.Publicado, true));
        processos.ObterVersaoAtualAsync(processoId, Arg.Any<CancellationToken>()).Returns(versao);
        processos.ObterVersaoVigenteAsync(processoId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(versao);
        return processos;
    }
}
