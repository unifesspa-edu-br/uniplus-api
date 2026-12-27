namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Application.Abstractions.Storage;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>Abre a segunda parte da classificação, o arquivo cujas inscrições o teste escolhe.</summary>
public sealed class AcessoAoArquivoDoResultadoTests
{
    private const string Endereco = "https://armazenamento.exemplo/arquivo.pdf?assinatura=ficticia";

    private static readonly string Identificadores = PermissaoSelecao.DadosIdentificadoresConsultar.Codigo;
    private static readonly string Sensiveis = PermissaoSelecao.DadosSensiveisConsultar.Codigo;

    private readonly IArmazenamentoDosArquivosVerificados _armazenamento = Substitute.For<IArmazenamentoDosArquivosVerificados>();

    public AcessoAoArquivoDoResultadoTests() => _armazenamento
        .GerarUrlDeLeituraAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>()).Returns(Endereco);

    [Fact(DisplayName = "Com as duas permissões, a leitura é registrada em cada inscrição do arquivo, com a de dados sensíveis, antes de emitir o endereço")]
    public async Task Obter_ComAsDuasPermissoes_RegistraEEmiteOEndereco()
    {
        Guid[] inscricoes = [Guid.CreateVersion7(), Guid.CreateVersion7()];
        CenarioDoDocumentoDoResultado cenario = await ProntoAsync(inscricoes);
        DecisoesDeAcessoDeTeste conta = cenario.ContaComAsDuas();

        Result<AcessoDocumentoAPublicarDto> acesso = await AbrirAsync(cenario, conta);

        acesso.Value.Should().Be(new AcessoDocumentoAPublicarDto(new(Endereco), CenarioDoDocumentoDoResultado.PedidoEm.AddMinutes(5)));
        await conta.RegistrouCadaInscricaoComAsync(Sensiveis, inscricoes);
        Received.InOrder(() =>
        {
            _ = conta.Verificador.RegistrarParaCadaAsync(
                Arg.Any<DecisaoPermitida>(), Arg.Any<string>(), Arg.Any<IReadOnlyCollection<Guid>>(), true, Arg.Any<CancellationToken>());
            _ = _armazenamento.GerarUrlDeLeituraAsync(Arg.Any<string>(), "anexo-i-parte-2.pdf", Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>());
        });
    }

    [Fact(DisplayName = "A planilha abre como o PDF, com o nome dela, e a leitura é registrada em cada inscrição do anexo inteiro")]
    public async Task Obter_Planilha_RegistraAsInscricoesDoAnexo()
    {
        Guid daSegundaParte = Guid.CreateVersion7();
        CenarioDoDocumentoDoResultado cenario = await ProntoAsync([daSegundaParte]);
        DecisoesDeAcessoDeTeste conta = cenario.ContaComAsDuas();
        ArquivoDoResultado planilha = cenario.Documento.Arquivos.First(static arquivo => arquivo.Formato == FormatoDeDocumento.Ods);

        (await AbrirAsync(cenario, conta, arquivoId: planilha.Id)).IsSuccess.Should().BeTrue();

        planilha.InscricaoIds.Should().HaveCount(2).And.Contain(daSegundaParte);
        await conta.RegistrouCadaInscricaoComAsync(Sensiveis, [.. planilha.InscricaoIds]);
        await _armazenamento.Received(1).GerarUrlDeLeituraAsync(
            Arg.Any<string>(), "anexo-i.ods", Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "As inscrições são registradas em grupos de 500, uma vez cada")]
    public async Task Obter_MuitasInscricoes_RegistraEmGrupos()
    {
        Guid[] inscricoes = [.. Enumerable.Range(0, 1001).Select(static _ => Guid.CreateVersion7())];
        CenarioDoDocumentoDoResultado cenario = await ProntoAsync([.. inscricoes, inscricoes[0]]);
        DecisoesDeAcessoDeTeste conta = cenario.ContaComAsDuas();
        List<Guid[]> grupos = [];
        await conta.Verificador.RegistrarParaCadaAsync(Arg.Any<DecisaoPermitida>(), Arg.Any<string>(),
            Arg.Do<IReadOnlyCollection<Guid>>(grupo => grupos.Add([.. grupo])), Arg.Any<bool>(), Arg.Any<CancellationToken>());

        (await AbrirAsync(cenario, conta)).IsSuccess.Should().BeTrue();

        grupos.Select(static grupo => grupo.Length).Should().Equal(500, 500, 1);
        grupos.SelectMany(static grupo => grupo).Should().Equal(inscricoes);
    }

    [Fact(DisplayName = "Quando o registro de um dos grupos falha, a falha segue e o endereço não é emitido")]
    public async Task Obter_RegistroFalha_NaoEmiteOEndereco()
    {
        CenarioDoDocumentoDoResultado cenario = await ProntoAsync([.. Enumerable.Range(0, 501).Select(static _ => Guid.CreateVersion7())]);
        DecisoesDeAcessoDeTeste conta = cenario.ContaComAsDuas();
        conta.Verificador.RegistrarParaCadaAsync(Arg.Any<DecisaoPermitida>(), Arg.Any<string>(),
            Arg.Is<IReadOnlyCollection<Guid>>(static grupo => grupo.Count == 1), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new RegistroDeAcessoNaoGravadoException());

        await FluentActions.Awaiting(() => AbrirAsync(cenario, conta)).Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>();

        await NaoDeveEmitirAsync();
    }

    [Theory(DisplayName = "Sem uma das permissões na unidade da fase, a recusa é a do processo não encontrado, a negativa é registrada e o documento não é lido")]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public async Task Obter_SemUmaDasPermissoes_RecusaAntesDeLer(bool comIdentificadores, bool comSensiveis)
    {
        CenarioDoDocumentoDoResultado cenario = await ProntoAsync([Guid.CreateVersion7()]);
        DecisoesDeAcessoDeTeste conta = cenario.ContaComAsDuas();
        if (!comIdentificadores) conta.NaUnidade(PermissaoSelecao.DadosIdentificadoresConsultar, Guid.CreateVersion7());
        if (!comSensiveis) conta.NaUnidade(PermissaoSelecao.DadosSensiveisConsultar, Guid.CreateVersion7());

        Result<AcessoDocumentoAPublicarDto> acesso = await AbrirAsync(cenario, conta);

        acesso.Error.Should().Be(AcessoAoProcesso.NaoEncontrado());
        conta.DecisoesRegistradas().Should().ContainSingle().Which.Should().BeOfType<DecisaoNegada>()
            .Which.Requisito.Permissao.Should().Be(comIdentificadores ? Sensiveis : Identificadores);
        await cenario.Documentos.DidNotReceiveWithAnyArgs().ObterDeCalculoDoItemAsync(default, default!, default, default);
        await NaoDeveEmitirAsync();
    }

    [Theory(DisplayName = "Fora de pronto, inclusive depois do prazo, não há arquivo a abrir")]
    [InlineData(0)]
    [InlineData(2)]
    public async Task Obter_SemEstarPronto_DocumentoNaoGerado(int horasDepoisDoPedido)
    {
        CenarioDoDocumentoDoResultado cenario = await CenarioDoDocumentoDoResultado.CriarAsync();
        cenario.Relogio.Advance(TimeSpan.FromHours(horasDepoisDoPedido));

        Result<AcessoDocumentoAPublicarDto> acesso = await AbrirAsync(cenario, cenario.ContaComAsDuas());

        acesso.Error!.Code.Should().Be(PublicacaoDoResultadoErrorCodes.DocumentoNaoGerado);
        await NaoDeveEmitirAsync();
    }

    [Fact(DisplayName = "O documento substituído não abre arquivo, mesmo tendo os arquivos guardados")]
    public async Task Obter_Substituido_DocumentoNaoGerado()
    {
        CenarioDoDocumentoDoResultado cenario = await ProntoAsync([Guid.CreateVersion7()]);
        cenario.Documento.EncerrarPorNovaEmissao(CenarioDoDocumentoDoResultado.PrazoAte);

        Result<AcessoDocumentoAPublicarDto> acesso = await AbrirAsync(cenario, cenario.ContaComAsDuas());

        acesso.Error!.Code.Should().Be(PublicacaoDoResultadoErrorCodes.DocumentoNaoGerado);
        await NaoDeveEmitirAsync();
    }

    [Fact(DisplayName = "O arquivo que não é do documento e o documento de outro item recebem a recusa do processo não encontrado, sem registro de leitura")]
    public async Task Obter_ForaDoDocumento_NaoEncontrado()
    {
        CenarioDoDocumentoDoResultado cenario = await ProntoAsync([Guid.CreateVersion7()]);
        DecisoesDeAcessoDeTeste conta = cenario.ContaComAsDuas();

        Result<AcessoDocumentoAPublicarDto> outroArquivo = await AbrirAsync(cenario, conta, arquivoId: Guid.CreateVersion7());
        Result<AcessoDocumentoAPublicarDto> outroItem = await AbrirAsync(cenario, conta, cenario.OutroItem);

        outroArquivo.Error.Should().Be(AcessoAoProcesso.NaoEncontrado());
        outroItem.Error.Should().Be(AcessoAoProcesso.NaoEncontrado());
        await conta.Verificador.DidNotReceiveWithAnyArgs().RegistrarParaCadaAsync(default!, default!, default!, default, default);
        await NaoDeveEmitirAsync();
    }

    [Fact(DisplayName = "O PDF gerado de documento publicado é recusado sem registrar a leitura")]
    public async Task Obter_DocumentoPublicado_RecusaSemRegistro()
    {
        CenarioDoDocumentoDoResultado cenario = await ProntoAsync([Guid.CreateVersion7()]);
        Guid id = cenario.Documento.Arquivos[0].DocumentoAPublicarId;
        cenario.Atos.ListarDocumentosJaUsadosAsync(cenario.ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<Guid> { id });
        DecisoesDeAcessoDeTeste conta = cenario.ContaComAsDuas();
        Result<AcessoDocumentoAPublicarDto> resposta = await AbrirAsync(cenario, conta);
        resposta.Error!.Code.Should().Be(PublicacaoDoResultadoErrorCodes.ArquivoApagado);
        await conta.Verificador.DidNotReceiveWithAnyArgs().RegistrarParaCadaAsync(default!, default!, default!, default, default);
        await NaoDeveEmitirAsync();
    }

    private static async Task<CenarioDoDocumentoDoResultado> ProntoAsync(Guid[] inscricoes)
    {
        CenarioDoDocumentoDoResultado cenario = await CenarioDoDocumentoDoResultado.CriarAsync();
        cenario.Concluir(inscricoes);
        return cenario;
    }

    private Task<Result<AcessoDocumentoAPublicarDto>> AbrirAsync(
        CenarioDoDocumentoDoResultado cenario, DecisoesDeAcessoDeTeste conta, ItemDaClassificacao? item = null, Guid? arquivoId = null)
    {
        ArquivoDoResultado? segundaParte = cenario.Documento.Arquivos.SingleOrDefault(static arquivo => arquivo.Parte == 2);
        return ObterAcessoAoArquivoDoResultadoQueryHandler.Handle(
            new(cenario.ProcessoId, item ?? cenario.Item, cenario.Documento.Id, arquivoId ?? segundaParte?.Id ?? Guid.CreateVersion7()),
            new(conta.Verificador), cenario.Consulta(), _armazenamento, cenario.Relogio, CancellationToken.None);
    }

    private Task<string> NaoDeveEmitirAsync() =>
        _armazenamento.DidNotReceiveWithAnyArgs().GerarUrlDeLeituraAsync(default!, default!, default, default);
}
