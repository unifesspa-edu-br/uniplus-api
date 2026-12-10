namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.PublicacaoDeTeste;

public sealed class ConferenciaDoAtoComAnexosIlegiveisTests
{
    [Fact(DisplayName = "Documento e tipo recusados saem na ordem mesmo com anexos ilegíveis na versão corrente")]
    public async Task Conferir_DocumentoETipoRecusadosComAnexosIlegiveis_DevolveRecusasNaOrdem()
    {
        (ProcessoSeletivo processo, VersaoConfiguracao vigente) = ProcessoPublicado("{}"u8.ToArray());
        ServicosDoCongelamentoDeTeste servicos = ServicosDoCongelamentoDeTeste.Para(processo);
        servicos.Documentos.ObterPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((DocumentoAPublicar?)null);
        servicos.TiposDeAto.ObterVigenteAsync("INEXISTENTE", Arg.Any<DateOnly>(), Arg.Any<CancellationToken>()).Returns((Unifesspa.UniPlus.Publicacoes.Contracts.TipoAtoPublicadoView?)null);
        BaseDaRetificacao baseDaRetificacao = new(vigente, PrecondicaoIfMatch.Curinga, "Correção", servicos.Codecs.Reidratar(vigente));
        OrigemDoCongelamento origem = new RetificacaoPeloDocumento(baseDaRetificacao, ConfiguracaoDeTeste.SemAlteracoes);
        EditalDeclarado edital = new("001/2026-R1", null, null, Guid.CreateVersion7(), null);

        Result<AtoEDocumentoConferidos> resultado = await servicos.AtoEDocumento().ConferirAsync(
            processo.Id, edital, NovoAto() with { TipoAtoCodigo = "INEXISTENTE" }, origem, CancellationToken.None);

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("documentoEditalId", ConferenciaDoDocumentoDoEdital.NaoEncontrado),
            ("ato.tipoAtoCodigo", ProcessoSeletivoErrorCodes.TipoDeAtoSemVersaoVigente));
    }
}
