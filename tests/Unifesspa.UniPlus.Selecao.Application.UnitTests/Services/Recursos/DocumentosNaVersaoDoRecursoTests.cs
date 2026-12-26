namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Quais arquivos cada versão do recurso inclui, e quando eles passam a constar como apresentados.</summary>
public sealed class DocumentosNaVersaoDoRecursoTests
{
    private readonly CenarioDosDocumentosDoRecurso _cenario = new();

    private CenarioDoRecurso Recurso => _cenario.Recurso;

    [Fact(DisplayName = "A versão inclui o arquivo confirmado que ainda está em verificação, e não o que não foi confirmado")]
    public async Task Apresentar_IncluiOConfirmado()
    {
        ArquivoDaApresentacao confirmado = await _cenario.EmVerificacao();
        ArquivoDaApresentacao pendente = await _cenario.Pendente();

        await ApresentarAsync();

        (await VersaoAtualAsync()).Conteudo.Documentos.Should().Equal(
            new DocumentoNoRecurso(confirmado.Id, DocumentosNoRecursoDoPsr.Laudo, OcorrenciaId: null, "Laudo", HashSha256: null));
        (confirmado.ApresentadoEm, pendente.ApresentadoEm).Should().Be((Recurso.Relogio.GetUtcNow(), null));
    }

    [Fact(DisplayName = "A versão registra a pessoa da família de que o documento é")]
    public void ParaAVersao_DocumentoDeFamiliar_RegistraAPessoa()
    {
        DocumentoExigido renda = DocumentoExigidoDeTeste.Novo().ComTipo("RENDA", "Comprovante de renda", "RENDA")
            .Reidratar(Guid.CreateVersion7());
        ApresentacaoDeDocumento doFamiliar = ApresentacaoDeDocumento.Criar(
            Guid.CreateVersion7(), Guid.CreateVersion7(), renda, "COMPOSICAO_FAMILIAR", "membro-1").Value!;
        ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(
            DocumentoDoArquivo.DoPreenchimento(doFamiliar.Id), doFamiliar.InscricaoId, renda, "application/pdf", 1024,
            Recurso.Relogio, TimeSpan.FromMinutes(10)).Value!;
        arquivo.Confirmar("\"etag\"", Recurso.Relogio).IsSuccess.Should().BeTrue();

        new ArquivosDoRecurso([doFamiliar], [arquivo]).ParaAVersao().Should()
            .ContainSingle().Which.OcorrenciaId.Should().Be("membro-1");
    }

    [Fact(DisplayName = "O arquivo já verificado entra na versão com o SHA-256")]
    public async Task Apresentar_Verificado_GuardaOHash()
    {
        ArquivoDaApresentacao arquivo = await _cenario.Verificado();

        await ApresentarAsync();

        (await VersaoAtualAsync()).Conteudo.Documentos.Should().ContainSingle().Which.HashSha256.Should().Be(arquivo.HashSha256);
    }

    [Fact(DisplayName = "O pedido recusado não marca o arquivo como apresentado")]
    public async Task Apresentar_Recusado_NaoMarcaOArquivo()
    {
        ArquivoDaApresentacao arquivo = await _cenario.Verificado();

        (await Recurso.Apresentar(CenarioDoRecurso.Pedido(texto: null))).IsFailure.Should().BeTrue();

        arquivo.JaFoiApresentado.Should().BeFalse();
    }

    [Fact(DisplayName = "Trocar o arquivo e alterar põe o novo na versão nova e mantém o anterior na versão em que foi enviado")]
    public async Task Alterar_ArquivoTrocado_MantemAVersaoAnterior()
    {
        ArquivoDaApresentacao anterior = await _cenario.Verificado();
        await ApresentarAsync();
        await _cenario.Retirar(anterior.Id);
        ArquivoDaApresentacao novo = await _cenario.EmVerificacao();

        (await Recurso.Alterar(CenarioDoRecurso.Pedido(), "\"1\"")).Value!.Recibo.Versao.Should().Be(2);

        (await ArquivosDoComprovanteAsync(1)).Should().Equal(anterior.Id);
        (await ArquivosDoComprovanteAsync(2)).Should().Equal(novo.Id);
        (await _cenario.Abrir(anterior.Id)).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "O arquivo que fica em duas versões guarda o instante da primeira")]
    public async Task Alterar_MesmoArquivo_MantemOInstanteDaPrimeiraVersao()
    {
        ArquivoDaApresentacao arquivo = await _cenario.Verificado();
        await ApresentarAsync();
        DateTimeOffset primeira = Recurso.Relogio.GetUtcNow();
        Recurso.Relogio.Advance(TimeSpan.FromMinutes(5));

        (await Recurso.Alterar(CenarioDoRecurso.Pedido("Peço também a revisão do peso da prova de matemática."), "\"1\"")).Errors.Should().BeEmpty();

        arquivo.ApresentadoEm.Should().Be(primeira);
    }

    [Theory(DisplayName = "O reenvio igual depois do prazo devolve o mesmo recibo, mesmo que a verificação tenha terminado no intervalo")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Reenvio_VerificacaoConcluidaNoIntervalo_DevolveOMesmoRecibo(bool aceito)
    {
        ArquivoDaApresentacao arquivo = await _cenario.EmVerificacao();
        ReciboDoRecursoDto recibo = await ApresentarAsync();
        Recurso.Relogio.SetUtcNow(CenarioDoRecurso.Fim.AddHours(1));
        (aceito ? arquivo.RegistrarVerificado(1024, new string('a', 64), FormatoPermitido.Pdf) : arquivo.PedirReenvio()).Should().BeTrue();

        Result<RecursoRecebidoDto> apresentacao = await Recurso.Apresentar(CenarioDoRecurso.Pedido());
        Result<RecursoRecebidoDto> alteracao = await Recurso.Alterar(CenarioDoRecurso.Pedido(), "\"1\"");

        (apresentacao.Value!.Criado, apresentacao.Value.Recibo).Should().Be((false, recibo));
        (alteracao.Value!.Criado, alteracao.Value.Recibo).Should().Be((false, recibo));
    }

    [Fact(DisplayName = "Um arquivo novo muda o conteúdo: a apresentação é recusada e a alteração cria a versão seguinte")]
    public async Task ArquivoNovo_MesmoTexto_EhOutroConteudo()
    {
        await ApresentarAsync();
        ArquivoDaApresentacao arquivo = await _cenario.EmVerificacao();

        (await Recurso.Apresentar(CenarioDoRecurso.Pedido())).Error!.Code.Should().Be(RecursoErrorCodes.JaApresentado);
        arquivo.JaFoiApresentado.Should().BeFalse();
        (await Recurso.Alterar(CenarioDoRecurso.Pedido(), "\"1\"")).Value!.Recibo.Versao.Should().Be(2);
        arquivo.JaFoiApresentado.Should().BeTrue();
    }

    private async Task<ReciboDoRecursoDto> ApresentarAsync()
    {
        Result<RecursoRecebidoDto> resposta = await Recurso.Apresentar(CenarioDoRecurso.Pedido());
        resposta.Errors.Should().BeEmpty();

        return resposta.Value!.Recibo;
    }

    private async Task<VersaoDoRecurso> VersaoAtualAsync() => (await Recurso.Recursos.ObterAsync(Recurso.Inscricao.Id, Recurso.Prazo.Id))!.VersaoAtual;

    private async Task<IEnumerable<Guid>> ArquivosDoComprovanteAsync(int versao) =>
        (await Recurso.ObterComprovante(versao)).Value!.Documentos.Select(static documento => documento.ArquivoId);
}
