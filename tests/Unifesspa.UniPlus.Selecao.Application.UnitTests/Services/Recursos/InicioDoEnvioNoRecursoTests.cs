namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class InicioDoEnvioNoRecursoTests
{
    [Fact(DisplayName = "O envio antes de recorrer devolve a URL e reserva o identificador que o recurso usará")]
    public async Task Iniciar_AntesDeRecorrer_ReservaOIdentificadorDoRecurso()
    {
        CenarioDosDocumentosDoRecurso cenario = new();

        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resposta = await cenario.Iniciar(DocumentosNoRecursoDoPsr.Laudo);
        await cenario.Recurso.Apresentar(CenarioDoRecurso.Pedido());

        resposta.Errors.Should().BeEmpty();
        resposta.Value!.UrlUpload.Should().Be(new Uri("https://armazenamento.exemplo/envio"));
        (await RecursoGravado(cenario)).Id.Should().Be(cenario.Documentos.Preenchimento!.RecursoId);
        cenario.Documentos.Documentos.Should().ContainSingle().Which.RecursoId.Should().Be(cenario.Documentos.Preenchimento.RecursoId);
    }

    [Fact(DisplayName = "O envio de quem já recorreu usa o identificador do recurso")]
    public async Task Iniciar_DepoisDeRecorrer_UsaOIdentificadorDoRecurso()
    {
        CenarioDosDocumentosDoRecurso cenario = new();
        await cenario.Recurso.Apresentar(CenarioDoRecurso.Pedido());

        await cenario.Iniciar(DocumentosNoRecursoDoPsr.Laudo);

        cenario.Documentos.Preenchimento!.RecursoId.Should().Be((await RecursoGravado(cenario)).Id);
    }

    [Fact(DisplayName = "Dois arquivos da mesma exigência ficam no mesmo documento; o de outra exigência, em outro documento do mesmo recurso")]
    public async Task Iniciar_VariosArquivos_ReunePorExigencia()
    {
        CenarioDosDocumentosDoRecurso cenario = new();

        await cenario.Iniciar(DocumentosNoRecursoDoPsr.Laudo);
        Guid recurso = cenario.Documentos.Preenchimento!.RecursoId;
        await cenario.Iniciar(DocumentosNoRecursoDoPsr.Laudo);
        await cenario.Iniciar(DocumentosNoRecursoDoPsr.Complementar);

        cenario.Documentos.Arquivos.Should().HaveCount(3);
        cenario.Documentos.Documentos.Select(static d => d.ExigenciaId).Should().Equal(DocumentosNoRecursoDoPsr.Laudo, DocumentosNoRecursoDoPsr.Complementar);
        cenario.Documentos.Documentos.Should().OnlyContain(d => d.RecursoId == recurso);
    }

    [Fact(DisplayName = "Prazo encerrado, formato e tamanho saem todos na mesma resposta, e nada é gravado")]
    public async Task Iniciar_ComVariosProblemas_MostraTodos()
    {
        CenarioDosDocumentosDoRecurso cenario = new();
        cenario.Recurso.Relogio.SetUtcNow(CenarioDoRecurso.Fim);

        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resposta = await cenario.Iniciar(
            DocumentosNoRecursoDoPsr.Laudo, "application/zip", LimiteDoTamanhoDoArquivo.TetoAbsolutoBytes + 1);

        Codigos(resposta).Should().Equal(
            RecursoErrorCodes.ForaDoPrazo, DocumentoDaInscricaoErrorCodes.FormatoNaoAceitoPelaExigencia, DocumentoDaInscricaoErrorCodes.TamanhoExcedido);
        await ConferirQueNadaFoiGravado(cenario);
    }

    [Fact(DisplayName = "Quem não participou do resultado recebe essa recusa junto com a da exigência")]
    public async Task Iniciar_SemDireitoEExigenciaDesconhecida_MostraAsDuas()
    {
        CenarioDosDocumentosDoRecurso cenario = new(enviada: false);

        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resposta = await cenario.Iniciar(Guid.CreateVersion7());

        Codigos(resposta).Should().Equal(RecursoErrorCodes.NaoParticipouDoResultado, DocumentoDaInscricaoErrorCodes.ExigenciaNaoEncontrada);
        await ConferirQueNadaFoiGravado(cenario);
    }

    public static TheoryData<Guid> ExigenciasQueORecursoNaoAceita => [DocumentosNoRecursoDoPsr.DaInscricao, DocumentosNoRecursoDoPsr.PorPessoaDaFamilia];

    [Theory(DisplayName = "A exigência de outro formulário e a que se repete por pessoa da família não são aceitas no recurso")]
    [MemberData(nameof(ExigenciasQueORecursoNaoAceita))]
    public async Task Iniciar_ExigenciaForaDoRecurso_Recusa(Guid exigencia)
    {
        CenarioDosDocumentosDoRecurso cenario = new();

        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resposta = await cenario.Iniciar(exigencia);

        resposta.Errors.Should().ContainSingle().Which.Should().Match<FieldError>(static e =>
            e.Field == "exigenciaId" && e.Error.Code == DocumentoDaInscricaoErrorCodes.ExigenciaNaoEncontrada);
    }

    [Fact(DisplayName = "Sem exigência, formato e tamanho, a resposta aponta os três campos")]
    public async Task Iniciar_PedidoVazio_ApontaOsCampos()
    {
        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resposta = await new CenarioDosDocumentosDoRecurso().Iniciar(null, null, null);

        resposta.Errors.Select(static e => e.Field).Should().BeEquivalentTo("exigenciaId", "tipoDeMidia", "tamanhoBytes");
    }

    [Fact(DisplayName = "O tamanho no limite da exigência é aceito, e um byte a mais é recusado")]
    public async Task Iniciar_TamanhoNoLimite()
    {
        CenarioDosDocumentosDoRecurso cenario = new();

        (await cenario.Iniciar(DocumentosNoRecursoDoPsr.Laudo, tamanho: DocumentosNoRecursoDoPsr.TamanhoMaximo)).Errors.Should().BeEmpty();
        Codigos(await cenario.Iniciar(DocumentosNoRecursoDoPsr.Laudo, tamanho: DocumentosNoRecursoDoPsr.TamanhoMaximo + 1))
            .Should().Equal(DocumentoDaInscricaoErrorCodes.TamanhoExcedido);
    }

    [Fact(DisplayName = "O prazo é conferido no instante em que a espera pela inscrição termina")]
    public async Task Iniciar_PrazoTerminouNaEspera_Recusa()
    {
        CenarioDosDocumentosDoRecurso cenario = new();
        cenario.Recurso.Relogio.SetUtcNow(CenarioDoRecurso.Fim.AddTicks(-1));
        (await cenario.Iniciar(DocumentosNoRecursoDoPsr.Laudo)).Errors.Should().BeEmpty();
        cenario.Recurso.Trava.When(static t => t.TravarAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()))
            .Do(_ => cenario.Recurso.Relogio.SetUtcNow(CenarioDoRecurso.Fim));

        Codigos(await cenario.Iniciar(DocumentosNoRecursoDoPsr.Laudo)).Should().Equal(RecursoErrorCodes.ForaDoPrazo);
    }

    [Fact(DisplayName = "O prazo que não é do processo responde como inexistente")]
    public async Task Iniciar_PrazoDesconhecido_NaoEncontrado()
    {
        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resposta =
            await new CenarioDosDocumentosDoRecurso().Iniciar(DocumentosNoRecursoDoPsr.Laudo, prazo: Guid.CreateVersion7());

        Codigos(resposta).Should().Equal(RecursoErrorCodes.PrazoNaoEncontrado);
    }

    [Fact(DisplayName = "O processo é travado antes da inscrição, e as duas travas vêm antes de ler os documentos")]
    public async Task Iniciar_TravaOProcessoEDepoisAInscricao()
    {
        CenarioDosDocumentosDoRecurso cenario = new();

        await cenario.Iniciar(DocumentosNoRecursoDoPsr.Laudo);

        Received.InOrder(() =>
        {
            _ = cenario.Recurso.Processos.TravarParaLeituraAsync(CenarioDoRecurso.ProcessoId, Arg.Any<CancellationToken>());
            _ = cenario.Recurso.Trava.TravarAsync(cenario.Recurso.Inscricao.Id, Arg.Any<CancellationToken>());
            _ = cenario.Documentos.Repositorio.AdicionarArquivoAsync(Arg.Any<ArquivoDaApresentacao>(), Arg.Any<CancellationToken>());
        });
    }

    [Fact(DisplayName = "O recurso é aceito sem o documento obrigatório")]
    public async Task Apresentar_SemODocumentoObrigatorio_Aceita()
    {
        CenarioDosDocumentosDoRecurso cenario = new();

        (await cenario.Recurso.Apresentar(CenarioDoRecurso.Pedido())).Errors.Should().BeEmpty();

        cenario.Documentos.Preenchimento.Should().BeNull();
    }

    [Fact(DisplayName = "O formulário do recurso mostra os documentos que ele aceita")]
    public async Task ObterFormulario_MostraOsDocumentosAceitos()
    {
        FormularioDoRecursoDto formulario = (await new CenarioDoRecurso().ObterFormulario()).Value!;

        formulario.DocumentosAceitos.Select(static d => (d.ExigenciaId, d.Nome, d.Obrigatorio)).Should().Equal(
            (DocumentosNoRecursoDoPsr.Laudo, "Laudo", true), (DocumentosNoRecursoDoPsr.Complementar, "Documento complementar", false));
        formulario.DocumentosAceitos.Should().OnlyContain(static d => d.TamanhoMaximoBytes == DocumentosNoRecursoDoPsr.TamanhoMaximo
            && d.FormatosAceitos.Count == Enum.GetValues<FormatoPermitido>().Count(static f => f != default));
    }

    private static IEnumerable<string> Codigos(Result<IniciarEnvioDeDocumentoDaInscricaoDto> resposta) => resposta.Errors.Select(static e => e.Error.Code);

    private static async Task<RecursoApresentado> RecursoGravado(CenarioDosDocumentosDoRecurso cenario) =>
        (await cenario.Recurso.Recursos.ObterAsync(cenario.Recurso.Inscricao.Id, cenario.Recurso.Prazo.Id))!;

    private static async Task ConferirQueNadaFoiGravado(CenarioDosDocumentosDoRecurso cenario)
    {
        cenario.Documentos.Arquivos.Should().BeEmpty();
        cenario.Recurso.UnidadeDeTrabalho.Received(1).DescartarAlteracoesNaoSalvas();
        await cenario.Recurso.UnidadeDeTrabalho.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }
}
