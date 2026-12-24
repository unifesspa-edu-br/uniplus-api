namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CadastrosDaBanca;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ImpedimentosDoParecerNoCadastroAbertoTests
{
    private static readonly PermissaoSelecao[] DeQuemAvalia = [PermissaoSelecao.AvaliacoesAvaliar, PermissaoSelecao.AvaliacoesConsultar];

    [Fact]
    public async Task Handle_CadastroProntoParaOParecer_NaoTemImpedimentoETrazAVersaoDosEnvios()
    {
        CenarioDaConsultaDosCadastros cenario = new(DeQuemAvalia);
        CadastroRecebido cadastro = ComDocumentoADecidir(cenario);
        cenario.EnviarHabilitacao(cadastro.Encaminhamento.ConvocacaoId, "BAIXA");

        CadastroAbertoDto aberto = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!;

        aberto.ImpedimentosDoParecer.Should().BeEmpty();
        aberto.PodeRegistrarParecer.Should().BeTrue();
        aberto.ETag.Should().Be(RevisaoDoCadastro.ETagDe(CenarioDaConsultaDosCadastros.VersaoDaLinha, cenario.ComprovantesDaLeitura(cadastro)));
        JsonSerializer.Serialize(aberto, JsonSerializerOptions.Web).Should().Contain("\"podeRegistrarParecer\":true").And.NotContain("eTag");
    }

    [Fact]
    public async Task Handle_NovoEnvio_MudaAVersaoDoCadastro()
    {
        CenarioDaConsultaDosCadastros cenario = new(DeQuemAvalia);
        CadastroRecebido cadastro = ComDocumentoADecidir(cenario);
        cenario.EnviarHabilitacao(cadastro.Encaminhamento.ConvocacaoId, "BAIXA");
        string antes = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!.ETag;

        cenario.EnviarHabilitacao(cadastro.Encaminhamento.ConvocacaoId, "BAIXA");

        (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!.ETag.Should().NotBe(antes);
    }

    [Fact]
    public async Task Handle_TodasAsRecusasDaSituacao_SemEnvio_VemJuntasNaOrdemDoRegistro()
    {
        CenarioDaConsultaDosCadastros cenario = new(DeQuemAvalia);
        CadastroRecebido cadastro = ComDocumentoADecidir(cenario);
        cenario.PublicarResultado(cadastro);
        cenario.ReabrirOEnvio(cadastro);

        CadastroAbertoDto aberto = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!;

        aberto.PodeRegistrarParecer.Should().BeFalse();
        Codigos(aberto).Should().Equal(AvaliacaoDaConvocacaoErrorCodes.ResultadoPublicado,
            AvaliacaoDaConvocacaoErrorCodes.EnvioEmAndamento, AvaliacaoDaConvocacaoErrorCodes.SemEnvio);
    }

    [Fact]
    public async Task Handle_DocumentoAproveitadoSemEnvioNaConvocacao_RecusaComoSemEnvio()
    {
        CenarioDaConsultaDosCadastros cenario = new(DeQuemAvalia);
        CadastroRecebido cadastro = ComDocumentoADecidir(cenario);
        cenario.EntregarNaInscricao(cenario.Exigencias[0].DocumentoExigido!);

        CadastroAbertoDto aberto = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!;

        aberto.Itens.Should().ContainSingle().Which.Arquivos.Should().ContainSingle("o documento da inscrição é aproveitado");
        aberto.EnviadoEm.Should().BeNull();
        Codigos(aberto).Should().Equal(AvaliacaoDaConvocacaoErrorCodes.SemEnvio);
    }

    [Fact]
    public async Task Handle_RespostaDeEnvioAnteriorEnviadaDeNovo_MudaAVersaoDoCadastro()
    {
        CenarioDaConsultaDosCadastros cenario = new(DeQuemAvalia);
        CadastroRecebido cadastro = ComDocumentoADecidir(cenario);
        Guid anterior = Guid.CreateVersion7();
        cenario.EnviarHabilitacao(anterior, "BAIXA");
        string antes = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!.ETag;

        cenario.EnviarHabilitacao(anterior, "ALTA");

        (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!.ETag.Should().NotBe(antes);
    }

    [Fact]
    public async Task Handle_ConfiguracaoPublicadaDepoisDaAutorizacao_AvisaAntesDeTudo()
    {
        CenarioDaConsultaDosCadastros cenario = new(DeQuemAvalia);
        CadastroRecebido cadastro = ComDocumentoADecidir(cenario);
        cenario.EnviarHabilitacao(cadastro.Encaminhamento.ConvocacaoId, "BAIXA");
        cenario.Processo.Publicar([cenario.Etapa], [.. cenario.Exigencias]);

        CadastroAbertoDto aberto = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!;

        Codigos(aberto).Should().Equal(AtoDaBancaErrorCodes.ConfiguracaoMudou);
    }

    [Fact]
    public async Task Handle_CadastroDeOutraPessoa_NaoContaOsDocumentos()
    {
        CenarioDaConsultaDosCadastros cenario = new([.. DeQuemAvalia, PermissaoSelecao.AvaliacoesConduzir]);
        CadastroRecebido cadastro = cenario.Receber(cenario.Publicar());
        cenario.PublicarResultado(cadastro);
        cenario.ReabrirOEnvio(cadastro);

        CadastroAbertoDto aberto = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!;

        Codigos(aberto).Should().Equal(AvaliacaoDaConvocacaoErrorCodes.ResultadoPublicado,
            AvaliacaoDaConvocacaoErrorCodes.EnvioEmAndamento, AvaliacaoDaConvocacaoErrorCodes.NaoAtribuidaAVoce);
    }

    [Fact]
    public async Task Handle_EnvioSemDocumentoDaBanca_AvisaQueNaoHaOQueDecidir()
    {
        CenarioDaConsultaDosCadastros cenario = new(DeQuemAvalia);
        CadastroRecebido cadastro = cenario.Receber(cenario.Publicar(), cenario.Designacao);
        cenario.EnviarHabilitacao(cadastro.Encaminhamento.ConvocacaoId, "BAIXA");

        CadastroAbertoDto aberto = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!;

        aberto.ImpedimentosDoParecer.Should().Equal(
            new ImpedimentoDoParecerDto(AvaliacaoDaConvocacaoErrorCodes.SemItemADecidir, AvaliacaoDaConvocacaoErrors.SemItemADecidir().Message));
    }

    private static CadastroRecebido ComDocumentoADecidir(CenarioDaConsultaDosCadastros cenario)
    {
        cenario.Exigencias.Add(ExigenciaDaEtapaDeTeste.Exigir(cenario.Etapa.Id, ClassificacaoDeProtecao.Pessoal));
        return cenario.Receber(cenario.Publicar(), cenario.Designacao);
    }

    private static IEnumerable<string> Codigos(CadastroAbertoDto aberto) => aberto.ImpedimentosDoParecer.Select(static impedimento => impedimento.Codigo);
}
