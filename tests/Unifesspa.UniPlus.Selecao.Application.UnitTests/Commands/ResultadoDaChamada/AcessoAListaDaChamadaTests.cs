namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ResultadoDaChamada;

using AwesomeAssertions;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Application.Abstractions.Storage;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Kernel.Tempo;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosAPublicar;
using Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Abre um arquivo da lista do resultado da chamada, com registro de acesso por inscrição do arquivo.</summary>
public sealed partial class AcessoAListaDaChamadaTests
{
    private const string Endereco = "https://armazenamento.exemplo/lista.pdf?assinatura=ficticia";

    private static readonly string Identificadores = PermissaoSelecao.DadosIdentificadoresConsultar.Codigo;
    private static readonly string Sensiveis = PermissaoSelecao.DadosSensiveisConsultar.Codigo;

    private readonly CenarioDaPublicacaoDoResultadoDaChamada _cenario = new();
    private readonly IArmazenamentoDosArquivosVerificados _armazenamento = Substitute.For<IArmazenamentoDosArquivosVerificados>();
    private readonly DecisoesDeAcessoDeTeste _conta = new("conta-ficticia",
        PermissaoSelecao.DadosIdentificadoresConsultar, PermissaoSelecao.DadosSensiveisConsultar);
    private VersaoConfiguracao _versao = null!;
    private ChamadaPublicadaView _chamada = null!;
    private DocumentoDoResultado _documento = null!;
    private DocumentoAPublicar _pdf = null!;
    private Guid? _arquivoId;

    public AcessoAListaDaChamadaTests() => _armazenamento
        .GerarUrlDeLeituraAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
        .Returns(Endereco);

    [Fact(DisplayName = "Com as três permissões, a leitura é registrada em cada inscrição do arquivo, com a de dados sensíveis, antes de emitir o endereço")]
    public async Task Abrir_ComAsPermissoes_RegistraCadaInscricaoEEmiteOEndereco()
    {
        Guid[] inscricoes = [Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7()];
        Preparar();
        Concluir(inscricoes);

        Result<AcessoDocumentoAPublicarDto> acesso = await AbrirAsync();

        acesso.Value.Should().Be(new AcessoDocumentoAPublicarDto(new(Endereco),
            _cenario.Chamadas.Agora.Add(ObterAcessoDocumentoAPublicarQueryHandler.TtlLeitura)));
        await VerificarRegistroEEnderecoAsync(inscricoes);
    }

    private async Task VerificarRegistroEEnderecoAsync(Guid[] inscricoes)
    {
        await _conta.Verificador.ReceivedWithAnyArgs(1).RegistrarParaCadaAsync(default!, default!, default!, default, default);
        await _conta.RegistrouCadaInscricaoComAsync(Sensiveis, inscricoes);
        await _armazenamento.ReceivedWithAnyArgs(1).GerarUrlDeLeituraAsync(default!, default!, default, default);
        Received.InOrder(() =>
        {
            _ = _conta.Verificador.RegistrarParaCadaAsync(
                Arg.Any<DecisaoPermitida>(), Arg.Any<string>(), Arg.Any<IReadOnlyCollection<Guid>>(), true, Arg.Any<CancellationToken>());
            _ = _armazenamento.GerarUrlDeLeituraAsync(Arg.Any<string>(), "lista.pdf", Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>());
        });
    }

    [Fact(DisplayName = "A planilha abre como o PDF e registra a leitura das inscrições dela")]
    public async Task Abrir_Planilha_RegistraAsInscricoesDoArquivo()
    {
        Guid[] inscricoes = [Guid.CreateVersion7(), Guid.CreateVersion7()];
        Preparar();
        Concluir(inscricoes);
        ArquivoDoResultado planilha = _documento.Arquivos.Single(static arquivo => arquivo.Formato == FormatoDeDocumento.Ods);

        Result<AcessoDocumentoAPublicarDto> acesso = await AbrirAsync(arquivoId: planilha.Id);

        acesso.IsSuccess.Should().BeTrue(acesso.Error?.Message);
        await _conta.Verificador.ReceivedWithAnyArgs(1).RegistrarParaCadaAsync(default!, default!, default!, default, default);
        await _conta.RegistrouCadaInscricaoComAsync(Sensiveis, inscricoes);
        await _armazenamento.Received(1).GerarUrlDeLeituraAsync(
            Arg.Any<string>(), "lista.ods", Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>());
        await _armazenamento.ReceivedWithAnyArgs(1).GerarUrlDeLeituraAsync(default!, default!, default, default);
    }

    [Fact(DisplayName = "Sem a permissão de publicar, a recusa é a do resultado não encontrado, sem ler o documento nem emitir o endereço")]
    public async Task Abrir_SemPublicar_RecusaSemLerODocumento()
    {
        Preparar();
        Concluir([Guid.CreateVersion7()]);
        _cenario.PermitirNaUnidade(UnidadesDeTeste.Ceps);

        Result<AcessoDocumentoAPublicarDto> acesso = await AbrirAsync();

        acesso.Error!.Code.Should().Be(ResultadoDaChamadaErrorCodes.NaoEncontrado);
        await _cenario.Chamadas.Documentos.DidNotReceiveWithAnyArgs().ObterDaChamadaAsync(default, default, default!, default, default);
        await NaoDeveRegistrarNemEmitirAsync();
    }

    [Fact(DisplayName = "Sem a permissão de dados identificadores, a recusa é a do processo não encontrado, a negativa é registrada e o documento não é lido")]
    public async Task Abrir_SemIdentificadores_RecusaSemLerODocumento()
    {
        Preparar();
        Concluir([Guid.CreateVersion7()]);
        _conta.Retirar(PermissaoSelecao.DadosIdentificadoresConsultar);

        Result<AcessoDocumentoAPublicarDto> acesso = await AbrirAsync();

        acesso.Error.Should().Be(AcessoAoProcesso.NaoEncontrado());
        _conta.DecisoesRegistradas().Should().ContainSingle().Which.Should().BeOfType<DecisaoNegada>()
            .Which.Requisito.Permissao.Should().Be(Identificadores);
        await _cenario.Chamadas.Documentos.DidNotReceiveWithAnyArgs().ObterDaChamadaAsync(default, default, default!, default, default);
        await NaoDeveRegistrarNemEmitirAsync();
    }

    [Fact(DisplayName = "Sem a permissão de dados sensíveis, a recusa é a do processo não encontrado, a negativa é registrada e o documento não é lido")]
    public async Task Abrir_SemSensiveis_RecusaSemLerODocumento()
    {
        Preparar();
        Concluir([Guid.CreateVersion7()]);
        _conta.Retirar(PermissaoSelecao.DadosSensiveisConsultar);

        Result<AcessoDocumentoAPublicarDto> acesso = await AbrirAsync();

        acesso.Error.Should().Be(AcessoAoProcesso.NaoEncontrado());
        _conta.DecisoesRegistradas().Should().ContainSingle().Which.Should().BeOfType<DecisaoNegada>()
            .Which.Requisito.Permissao.Should().Be(Sensiveis);
        await _cenario.Chamadas.Documentos.DidNotReceiveWithAnyArgs().ObterDaChamadaAsync(default, default, default!, default, default);
        await NaoDeveRegistrarNemEmitirAsync();
    }

    [Fact(DisplayName = "Quem está inscrito no processo é recusado, sem registro de leitura nem endereço")]
    public async Task Abrir_Inscrito_RecusaSemEmitirOEndereco()
    {
        Preparar();
        Concluir([Guid.CreateVersion7()]);
        _conta.InscritaNoProcesso();

        Result<AcessoDocumentoAPublicarDto> acesso = await AbrirAsync();

        acesso.Error!.Code.Should().Be(ProcessoSeletivoErrorCodes.ImpedidoPorInscricaoNoProcesso);
        await NaoDeveRegistrarNemEmitirAsync();
    }

    [Fact(DisplayName = "O impedimento da decisão de publicar recusa a abertura antes de ler o documento")]
    public async Task Abrir_ImpedidaNaPublicacao_RecusaSemLerODocumento()
    {
        Preparar();
        Concluir([Guid.CreateVersion7()]);
        _cenario.ImpedirPorInscricao();

        Result<AcessoDocumentoAPublicarDto> acesso = await AbrirAsync();

        acesso.Error!.Code.Should().Be(ProcessoSeletivoErrorCodes.ImpedidoPorInscricaoNoProcesso);
        await _cenario.Chamadas.Documentos.DidNotReceiveWithAnyArgs().ObterDaChamadaAsync(default, default, default!, default, default);
        await NaoDeveRegistrarNemEmitirAsync();
    }

    [Fact(DisplayName = "O documento de outra chamada é recusado como resultado não encontrado, sem emitir endereço")]
    public async Task Abrir_DocumentoDeOutraChamada_RecusaSemEmitirOEndereco()
    {
        Preparar();
        Concluir([Guid.CreateVersion7()]);
        ChamadaPublicadaView outra = _cenario.Chamadas.Chamar(_versao, numero: 2);

        Result<AcessoDocumentoAPublicarDto> acesso = await AbrirAsync(chamadaId: outra.ChamadaId);

        acesso.Error!.Code.Should().Be(ResultadoDaChamadaErrorCodes.NaoEncontrado);
        await NaoDeveRegistrarNemEmitirAsync();
    }

    [Fact(DisplayName = "O arquivo que não é do documento é recusado como processo não encontrado, sem emitir endereço")]
    public async Task Abrir_ArquivoDeOutroDocumento_RecusaSemEmitirOEndereco()
    {
        Preparar();
        Concluir([Guid.CreateVersion7()]);

        Result<AcessoDocumentoAPublicarDto> acesso = await AbrirAsync(arquivoId: Guid.CreateVersion7());

        acesso.Error.Should().Be(AcessoAoProcesso.NaoEncontrado());
        await NaoDeveRegistrarNemEmitirAsync();
    }

    [Fact(DisplayName = "O documento que não está pronto não tem arquivo a abrir, e nada é registrado")]
    public async Task Abrir_DocumentoNaoPronto_DocumentoNaoGerado()
    {
        Preparar();

        Result<AcessoDocumentoAPublicarDto> acesso = await AbrirAsync();

        acesso.Error!.Code.Should().Be(PublicacaoDoResultadoErrorCodes.DocumentoNaoGerado);
        await NaoDeveRegistrarNemEmitirAsync();
    }

    [Fact(DisplayName = "O documento substituído não abre arquivo, mesmo tendo os arquivos guardados")]
    public async Task Abrir_DocumentoSubstituido_DocumentoNaoGerado()
    {
        Preparar();
        Concluir([Guid.CreateVersion7()]);
        _documento.EncerrarPorNovaEmissao(_cenario.Chamadas.Agora.AddMinutes(1));

        Result<AcessoDocumentoAPublicarDto> acesso = await AbrirAsync();

        acesso.Error!.Code.Should().Be(PublicacaoDoResultadoErrorCodes.DocumentoNaoGerado);
        await NaoDeveRegistrarNemEmitirAsync();
    }

    [Fact(DisplayName = "O arquivo que já foi usado em ato não está mais disponível, e nada é registrado")]
    public async Task Abrir_ArquivoApagado_RecusaSemRegistrar()
    {
        Preparar();
        Concluir([Guid.CreateVersion7()]);
        _cenario.Chamadas.Atos.ListarDocumentosJaUsadosAsync(_cenario.ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(),
            Arg.Any<CancellationToken>()).Returns(new HashSet<Guid> { _pdf.Id });

        Result<AcessoDocumentoAPublicarDto> acesso = await AbrirAsync();

        acesso.Error!.Code.Should().Be(PublicacaoDoResultadoErrorCodes.ArquivoApagado);
        await NaoDeveRegistrarNemEmitirAsync();
    }

    [Fact(DisplayName = "Quando o registro da leitura falha, a falha segue e o endereço não é emitido")]
    public async Task Abrir_RegistroFalha_NaoEmiteOEndereco()
    {
        Preparar();
        Concluir([Guid.CreateVersion7()]);
        _conta.Verificador.RegistrarParaCadaAsync(Arg.Any<DecisaoPermitida>(), Arg.Any<string>(),
            Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new RegistroDeAcessoNaoGravadoException());

        await FluentActions.Awaiting(() => AbrirAsync()).Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>();

        await _armazenamento.DidNotReceiveWithAnyArgs().GerarUrlDeLeituraAsync(default!, default!, default, default);
    }

    private void Preparar()
    {
        _versao = _cenario.PublicarVersao();
        _chamada = _cenario.Chamadas.Chamar(_versao);
        _documento = DocumentoDoResultado.Pedir(OcorrenciaDoItemDoEdital.Criar(_cenario.ProcessoId, Chave(), 1),
            new ChamadaDeOrigem(_chamada.ChamadaId), _versao.Id, new string('a', 64),
            new("conta-ficticia", "Pessoa fictícia", _cenario.Chamadas.Agora), _cenario.Chamadas.Agora.AddHours(1),
            AssinantesDaEmissao.Criar([new AssinanteApto(1, "conta-ficticia", "Pessoa fictícia")]));
        _cenario.Chamadas.Documentos.ObterDaChamadaAsync(_cenario.ProcessoId, _chamada.ChamadaId, Chave(), _documento.Id,
            Arg.Any<CancellationToken>()).Returns(_documento);
    }

    private void Concluir(Guid[] inscricoes)
    {
        _pdf = Gravado("lista.pdf", FormatoDeDocumento.Pdf);
        DocumentoAPublicar ods = Gravado("lista.ods", FormatoDeDocumento.Ods);
        _documento.Concluir([new(AnexoDoResultado.ResultadoDaHabilitacao, 1, 1, _pdf, inscricoes),
            new(AnexoDoResultado.ResultadoDaHabilitacao, 1, 1, ods, inscricoes)], _cenario.Chamadas.Agora);
        _arquivoId = _documento.Arquivos.Single(static arquivo => arquivo.Formato == FormatoDeDocumento.Pdf).Id;
        _cenario.Documentos.ListarDoProcessoAsync(_cenario.ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(pedido => new[] { _pdf, ods }.Where(arquivo => pedido.ArgAt<IReadOnlyCollection<Guid>>(1).Contains(arquivo.Id)).ToArray());
        _cenario.Documentos.ListarAssinadosDosArquivosAsync(_cenario.ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<DocumentoAPublicar>>([]));
        _cenario.Chamadas.Atos.ListarDocumentosJaUsadosAsync(_cenario.ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlySet<Guid>>(new HashSet<Guid>()));
    }

    private DocumentoAPublicar Gravado(string nome, FormatoDeDocumento formato)
    {
        DocumentoAPublicar arquivo = DocumentoAPublicar.IniciarGerado(_cenario.ProcessoId, nome, formato, _cenario.Chamadas.Agora.AddHours(1));
        arquivo.RegistrarGerado(100, new string('d', 64), _cenario.Chamadas.Agora);
        return arquivo;
    }

    private string Chave() => IdentidadeDoItemDoEdital.DaFase(_cenario.Habilitacao,
        _cenario.Habilitacao.Produtos.Single(produto => produto.Id == _cenario.ProdutoId)).Chave;

    private RelogioFixo Relogio() => new(_cenario.Chamadas.Agora);

    private ItemDaChamada Item() => new(_cenario.Chamadas.Chamadas, _cenario.Chamadas.Processos, _cenario.Chamadas.Codecs, Relogio());

    private AcessoAPublicacaoDaChamada Publicacao() => new(Item(), _cenario.Fases, _cenario.Chamadas.Verificador);

    private ConsultaDoDocumentoDoResultado Consulta() => new(_cenario.Chamadas.Vigentes, _cenario.Chamadas.Documentos, _cenario.Documentos,
        new(_conta.Verificador), Relogio(), new(_cenario.Chamadas.Atos, _cenario.Documentos), _cenario.Chamadas.Calculos);

    private ConsultaDaListaDaChamada Lista() => new(Publicacao(), _cenario.Chamadas.Localizacao(), _cenario.Chamadas.Documentos, Consulta(),
        new(_conta.Verificador), new EnvioDosConvocados(_cenario.Chamadas.Envios), Relogio());

    private AberturaDoArquivoDaListaDaChamada Abertura() =>
        new(Lista(), Consulta(), new(_conta.Verificador), _armazenamento, Relogio());

    private Task<Result<AcessoDocumentoAPublicarDto>> AbrirAsync(Guid? chamadaId = null, Guid? arquivoId = null) =>
        ObterAcessoAoArquivoDaListaDaChamadaQueryHandler.Handle(
            new(_cenario.ProcessoId, _cenario.Habilitacao.Id, chamadaId ?? _chamada.ChamadaId, _cenario.ProdutoId, _documento.Id,
                arquivoId ?? _arquivoId ?? Guid.CreateVersion7()), Abertura(), CancellationToken.None);

    private async Task NaoDeveRegistrarNemEmitirAsync()
    {
        await _conta.Verificador.DidNotReceiveWithAnyArgs().RegistrarParaCadaAsync(default!, default!, default!, default, default);
        await _armazenamento.DidNotReceiveWithAnyArgs().GerarUrlDeLeituraAsync(default!, default!, default, default);
    }
}
