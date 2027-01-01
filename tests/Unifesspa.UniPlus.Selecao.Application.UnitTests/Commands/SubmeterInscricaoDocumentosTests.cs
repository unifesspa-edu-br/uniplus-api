namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.Inscricoes;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static EditalComDocumentoPorPessoaDeTeste;
using static FormularioDoEnvioDeTeste;
using static SubmeterDeTeste;

/// <summary>
/// O envio conta os arquivos dos documentos obrigatórios.
/// </summary>
public sealed class SubmeterInscricaoDocumentosTests
{
    private readonly VersaoConfiguracao _versao;
    private readonly ConfiguracaoPublicada _configuracao;
    private readonly VersaoTermoEscolhida _termo;
    private DocumentoExigido _laudo = null!;
    private DocumentoExigido _naoSeAplica = null!;

    public SubmeterInscricaoDocumentosTests() =>
        (_versao, _configuracao, _termo) = MontarVersaoComItemObrigatorioETermo(exigencias: Exigencias);

    [Fact]
    public async Task Handle_DocumentoObrigatorioAusente_RecusaSemRemoverArquivos()
    {
        (Result<ReciboDaInscricaoDto> resultado, IDocumentoDaInscricaoRepository documentos, _, _, _) = await EnviarAsync(comLaudo: false);
        resultado.IsFailure.Should().BeTrue();
        resultado.Errors.Should().ContainSingle(e => e.Error.Code == InscricaoErrorCodes.DocumentoObrigatorioAusente);
        await documentos.DidNotReceiveWithAnyArgs().RemoverArquivoAsync(default!, default);
    }

    [Fact]
    public async Task Handle_DocumentoObrigatorioEmVerificacao_OrientaAguardar()
    {
        (Result<ReciboDaInscricaoDto> resultado, _, _, _, _) = await EnviarAsync(comLaudo: false, laudoEmVerificacao: true);
        resultado.Errors.Should().ContainSingle(e => e.Error.Code == InscricaoErrorCodes.DocumentoObrigatorioEmVerificacao)
            .Which.Error.Message.Should().Be("Aguarde a verificação completa dos documentos obrigatórios para enviar a inscrição.");
    }

    [Fact]
    public async Task Handle_DocumentoEItemObrigatoriosAusentes_AcumulaRecusas()
    {
        (Result<ReciboDaInscricaoDto> resultado, _, _, _, _) = await EnviarAsync(comLaudo: false, semApelido: true);
        resultado.Errors.Select(static e => e.Error.Code).Should().Contain(InscricaoErrorCodes.DocumentoObrigatorioAusente)
            .And.Contain(c => c != InscricaoErrorCodes.DocumentoObrigatorioAusente);
    }

    [Fact]
    public async Task Handle_DocumentoObrigatorioVerificado_ConstaDoComprovante()
    {
        (Result<ReciboDaInscricaoDto> resultado, _, _, _, Inscricao enviada) = await EnviarAsync(comLaudo: true);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        DocumentoDoComprovante comprovante = Emitido(enviada).Documentos.Should().ContainSingle().Subject;
        comprovante.Nome.Should().Be("Laudo");
        comprovante.Situacao.Should().Be(SituacaoDoDocumento.Satisfeita.Codigo());
        comprovante.Arquivos.Should().Equal(new ArquivoDoComprovante(new string('a', 64), 1024, "PDF"));
    }

    [Fact]
    public async Task Handle_ExigenciaDeixaDeSeAplicar_ConservaArquivo()
    {
        (Result<ReciboDaInscricaoDto> resultado, IDocumentoDaInscricaoRepository documentos, _, ArquivoDaApresentacao arquivo, _) = await EnviarAsync(comLaudo: true);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        arquivo.Situacao.Should().Be(SituacaoDoArquivoDoCandidato.Verificado);
        await documentos.DidNotReceive().RemoverArquivoAsync(arquivo, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ExigenciaAplicavel_ConservaArquivo()
    {
        (Result<ReciboDaInscricaoDto> resultado, IDocumentoDaInscricaoRepository documentos, ArquivoDaApresentacao arquivo, _, _) = await EnviarAsync(comLaudo: true);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        arquivo.Situacao.Should().Be(SituacaoDoArquivoDoCandidato.Verificado);
        await documentos.DidNotReceive().RemoverArquivoAsync(arquivo, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Com a residência e o RG de Marina, o envio recusa por Otávio, no campo dele")]
    public async Task Handle_FaltaODocumentoDeUmaPessoa_RecusaPorEla()
    {
        (CenarioDoEnvioDeTeste cenario, EditalComDocumentoPorPessoaDeTeste edital) = NaInscricao();
        Anexar(cenario, (edital.Residencia, null, true), (edital.Rg, Marina, true));

        Result<ReciboDaInscricaoDto> resultado = await cenario.SubmeterAsync(cenario.Pedido with { Grupos = Pessoas() });

        Sequencia(resultado.Errors).Should().Equal(edital.FaltaDe(Otavio));
    }

    [Fact(DisplayName = "Com a residência, o RG de Marina e a CNH de Otávio, o envio é aceito")]
    public async Task Handle_DocumentoDeCadaPessoa_Aceita()
    {
        (CenarioDoEnvioDeTeste cenario, EditalComDocumentoPorPessoaDeTeste edital) = NaInscricao();
        Anexar(cenario, (edital.Residencia, null, true), (edital.Rg, Marina, true), (edital.Cnh, Otavio, true));

        Result<ReciboDaInscricaoDto> resultado = await cenario.SubmeterAsync(cenario.Pedido with { Grupos = Pessoas() });

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
    }

    [Fact(DisplayName = "Só com a residência, o envio recusa por Marina e por Otávio")]
    public async Task Handle_SoODocumentoComum_RecusaPorCadaPessoa()
    {
        (CenarioDoEnvioDeTeste cenario, EditalComDocumentoPorPessoaDeTeste edital) = NaInscricao();
        Anexar(cenario, (edital.Residencia, null, true));

        Result<ReciboDaInscricaoDto> resultado = await cenario.SubmeterAsync(cenario.Pedido with { Grupos = Pessoas() });

        Sequencia(resultado.Errors).Should().Equal(edital.FaltaDe(Marina), edital.FaltaDe(Otavio));
    }

    [Fact(DisplayName = "Com a CNH de Otávio ainda em verificação, o envio pede para esperar, no campo dele")]
    public async Task Handle_DocumentoDaPessoaEmVerificacao_PedeEspera()
    {
        (CenarioDoEnvioDeTeste cenario, EditalComDocumentoPorPessoaDeTeste edital) = NaInscricao();
        Anexar(cenario, (edital.Residencia, null, true), (edital.Rg, Marina, true), (edital.Cnh, Otavio, false));

        Result<ReciboDaInscricaoDto> resultado = await cenario.SubmeterAsync(cenario.Pedido with { Grupos = Pessoas() });

        Sequencia(resultado.Errors).Should().Equal(($"documentos.{edital.Rg.Id}.{Otavio}", InscricaoErrorCodes.DocumentoObrigatorioEmVerificacao,
            "Aguarde a verificação completa dos documentos obrigatórios para enviar a inscrição."));
    }

    // Os arquivos que o repositório devolve para a inscrição, cada um na apresentação da exigência e da pessoa.
    private static void Anexar(CenarioDoEnvioDeTeste cenario, params (DocumentoExigido Documento, string? Pessoa, bool Verificado)[] anexos)
    {
        List<ApresentacaoDeDocumento> apresentacoes = [.. anexos.Select(a => ApresentacaoDeDocumento.Criar(
            cenario.Inscricao.Id, Guid.NewGuid(), a.Documento, a.Pessoa is null ? null : Grupo, a.Pessoa).Value!)];
        cenario.Documentos.ListarApresentacoesDaInscricaoAsync(cenario.Inscricao.Id, Arg.Any<CancellationToken>()).Returns(apresentacoes);
        cenario.Documentos.ListarArquivosDaInscricaoAsync(cenario.Inscricao.Id, Arg.Any<CancellationToken>())
            .Returns([.. anexos.Zip(apresentacoes, (a, apresentacao) => Confirmado(cenario.Inscricao, apresentacao, a.Documento, a.Verificado))]);
    }

    private (IReadOnlyList<DocumentoExigido>, IReadOnlyList<RegraDeComprovacao>) Exigencias(ProcessoSeletivo processo)
    {
        Guid fase = processo.CronogramaFases.First(static f => f.ColetaInscricao).Id;
        _laudo = Documento(fase, "Laudo", Aplicabilidade.Geral, []);
        _naoSeAplica = Documento(fase, "Outro", Aplicabilidade.Condicional,
            [CondicaoGatilho.Criar(0, "APELIDO", Operador.Igual, JsonSerializer.SerializeToElement("Outro")).Value!]);
        return ([_laudo, _naoSeAplica], [RegraDeComprovacao.CriarRegraDeDocumento(_laudo, 0).Value!, RegraDeComprovacao.CriarRegraDeDocumento(_naoSeAplica, 1).Value!]);
    }

    private static DocumentoExigido Documento(Guid fase, string nome, Aplicabilidade aplicabilidade, IReadOnlyList<CondicaoGatilho> condicoes) =>
        DocumentoExigidoDeTeste.Novo()
            .NaFase(fase)
            .ComTipo(nome.ToUpperInvariant(), nome, "CAT")
            .ComAplicabilidade(aplicabilidade)
            .ComCondicoes(condicoes)
            .NoFormulario(PapelDoFormularioDeTeste.Inscricao)
            .Criar().Value!;

    private async Task<(Result<ReciboDaInscricaoDto>, IDocumentoDaInscricaoRepository, ArquivoDaApresentacao, ArquivoDaApresentacao, Inscricao)> EnviarAsync(
        bool comLaudo, bool semApelido = false, bool laudoEmVerificacao = false)
    {
        Cpf cpf = PersonasDeTeste.FernandaDrumond;
        Inscricao inscricao = NovaInscricao(cpf, "conta-1", _versao.Id);
        (IInscricaoRepository inscricoes, IConsultasDaInscricaoDoDono consultas, IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope codecs) = PortasPara(inscricao, _versao, _configuracao);
        (IDocumentoDaInscricaoRepository documentos, ArquivoDaApresentacao fixado, ArquivoDaApresentacao orfao) = MontarDocumentos(inscricao, comLaudo, laudoEmVerificacao);
        Result<ReciboDaInscricaoDto> resultado = await new SubmissaoDeTeste(inscricoes, processos, codecs, Substitute.For<IUnitOfWork>(), UsuarioComCpf(cpf))
        {
            Consultas = consultas,
            Documentos = documentos,
        }.SubmeterAsync(new SubmeterInscricaoCommand(ProcessoId, Pedido(cpf, semApelido), PrecondicaoIfMatch.DeTags([inscricao.ETag])));
        Guardar(inscricao, inscricoes);
        return (resultado, documentos, fixado, orfao, inscricao);
    }

    private InscricaoRequest Pedido(Cpf cpf, bool semApelido)
    {
        InscricaoRequest pedido = RequestComApelidoETermoAceito(cpf, _termo, _configuracao);
        return semApelido ? pedido with { Respostas = pedido.Respostas!.Where(static r => r.Key != "APELIDO").ToDictionary(static r => r.Key, static r => r.Value) } : pedido;
    }

    private (IDocumentoDaInscricaoRepository, ArquivoDaApresentacao, ArquivoDaApresentacao) MontarDocumentos(Inscricao inscricao, bool comLaudo, bool laudoEmVerificacao)
    {
        ApresentacaoDeDocumento doLaudo = ApresentacaoDeDocumento.Criar(inscricao.Id, Guid.NewGuid(), _laudo, null, null).Value!;
        ApresentacaoDeDocumento doOutro = ApresentacaoDeDocumento.Criar(inscricao.Id, Guid.NewGuid(), _naoSeAplica, null, null).Value!;
        ArquivoDaApresentacao fixado = Confirmado(inscricao, doLaudo, _laudo, comLaudo);
        ArquivoDaApresentacao orfao = Confirmado(inscricao, doOutro, _naoSeAplica);
        IDocumentoDaInscricaoRepository documentos = Substitute.For<IDocumentoDaInscricaoRepository>();
        documentos.ListarApresentacoesDaInscricaoAsync(inscricao.Id, Arg.Any<CancellationToken>()).Returns([doLaudo, doOutro]);
        documentos.ListarArquivosDaInscricaoAsync(inscricao.Id, Arg.Any<CancellationToken>()).Returns(comLaudo || laudoEmVerificacao ? [fixado, orfao] : [orfao]);
        return (documentos, fixado, orfao);
    }

    private static ArquivoDaApresentacao Confirmado(Inscricao inscricao, ApresentacaoDeDocumento apresentacao, DocumentoExigido exigencia, bool verificado = true)
    {
        ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(
            DocumentoDoArquivo.DoPreenchimento(apresentacao.Id), inscricao.Id, exigencia, "application/pdf", 1024, new RelogioFixo(DateTimeOffset.UnixEpoch), TimeSpan.FromMinutes(15)).Value!;
        arquivo.Confirmar("\"etag\"", new RelogioFixo(DateTimeOffset.UnixEpoch));
        if (verificado)
        {
            arquivo.RegistrarVerificado(1024, new string('a', 64), FormatoPermitido.Pdf);
        }
        return arquivo;
    }
}
