namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CadastrosDaBanca;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;

public sealed class ObterCadastroDaBancaQueryHandlerTests
{
    private static readonly PermissaoSelecao[] DeQuemAvalia = [PermissaoSelecao.AvaliacoesAvaliar, PermissaoSelecao.AvaliacoesConsultar];

    [Fact]
    public async Task Handle_CadastroQueEstaComAPessoa_TrazOsCamposDaListaESemNadaADecidir()
    {
        CenarioDaConsultaDosCadastros cenario = new(DeQuemAvalia);
        CadastroRecebido cadastro = cenario.Receber(cenario.Publicar(), cenario.Designacao);

        CadastroAbertoDto aberto = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!;

        aberto.Should().BeEquivalentTo(new CadastroAbertoDto(
            cadastro.Avaliacao.Id, new("LB_PPI", "LB_PPI"),
            new(cadastro.Encaminhamento.ChamadaId, CenarioDaConsultaDosCadastros.NumeroDaChamadaRecebida), "EM_ANALISE", true, null)
        {
            MotivosDeDecisao = [],
            ItensDeConferencia = [],
        });
    }

    [Fact]
    public async Task Handle_CadastroDisponivel_QuemAvaliaNaoAbreNemTemAcessoDecidido()
    {
        CenarioDaConsultaDosCadastros cenario = new(DeQuemAvalia);
        CadastroRecebido cadastro = cenario.Receber(cenario.Publicar());

        Result<CadastroAbertoDto> resultado = await cenario.AbrirAsync(cadastro.Avaliacao.Id);

        await ConferirNaoEncontradoAsync(cenario, resultado);
    }

    [Fact]
    public async Task Handle_CadastroForaDoQueAPessoaVe_RespondeNaoEncontrado()
    {
        CenarioDaConsultaDosCadastros cenario = new(DeQuemAvalia);

        await ConferirNaoEncontradoAsync(cenario, await cenario.AbrirAsync(Guid.CreateVersion7()));
    }

    [Fact]
    public async Task Handle_CadastroDisponivel_QuemConduzAbre()
    {
        CenarioDaConsultaDosCadastros cenario = new([.. DeQuemAvalia, PermissaoSelecao.AvaliacoesConduzir]);
        CadastroRecebido cadastro = cenario.Receber(cenario.Publicar());

        CadastroAbertoDto aberto = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!;

        aberto.Should().BeEquivalentTo(new { Situacao = "DISPONIVEL", AtribuidaAMim = false });
    }

    [Fact]
    public async Task Handle_SemPermissaoDeConsultarAAvaliacao_RespondeComoCadastroInexistente()
    {
        CenarioDaConsultaDosCadastros cenario = new(PermissaoSelecao.AvaliacoesAvaliar);
        CadastroRecebido cadastro = cenario.Receber(cenario.Publicar(), cenario.Designacao);

        Result<CadastroAbertoDto> resultado = await cenario.AbrirAsync(cadastro.Avaliacao.Id);

        Result<CadastroAbertoDto> inexistente = await cenario.AbrirAsync(Guid.CreateVersion7());

        resultado.Error.Should().Be(AvaliacaoDaConvocacaoErrors.NaoEncontrada());
        resultado.Error.Should().Be(inexistente.Error);
        await cenario.Motivos.DidNotReceiveWithAnyArgs().ListarDaVersaoPublicadaAsync(default, default, default);
    }

    [Fact]
    public async Task Handle_CadastroAberto_ExigeAConsultaDaAvaliacaoDaInscricao()
    {
        CenarioDaConsultaDosCadastros cenario = new(DeQuemAvalia);
        CadastroRecebido cadastro = cenario.Receber(cenario.Publicar(), cenario.Designacao);

        string consultar = PermissaoSelecao.AvaliacoesConsultar.Requisito.Permissao;

        await cenario.AbrirAsync(cadastro.Avaliacao.Id);

        await cenario.Verificador.Received(1).ExigirAsync(
            Arg.Is<PermissionRequirement>(requisito => requisito.Permissao == consultar),
            Arg.Is<ResourceContext?>(recurso => recurso!.InscricaoId == cenario.Processo.InscricaoId && recurso.Banca!.BancaId == cenario.Banca.Id),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_MotivosDaVersao_TrazSoOsDaEtapaEDoTipoQueABancaAvaliaEmOrdem()
    {
        CenarioDaConsultaDosCadastros cenario = new(DeQuemAvalia);

        IReadOnlyList<MotivoParaDecidirDto> motivos = await MotivosAsync(cenario,
            cenario.Motivo(TipoMotivoDeDecisao.AnaliseDocumental, "RENDA_ACIMA"),
            cenario.Motivo(TipoMotivoDeDecisao.AnaliseDocumental, "DOCUMENTO_ILEGIVEL"),
            cenario.Motivo(TipoMotivoDeDecisao.Heteroidentificacao, "OUTRO_TIPO"),
            cenario.Motivo(TipoMotivoDeDecisao.AnaliseDocumental, "OUTRA_ETAPA", LugarDaDecisao.DaEtapa(Guid.CreateVersion7())),
            cenario.Motivo(TipoMotivoDeDecisao.AnaliseDocumental, "DE_UMA_FASE", LugarDaDecisao.DaFase(Guid.CreateVersion7())));

        motivos.Select(static motivo => motivo.Codigo).Should().Equal("DOCUMENTO_ILEGIVEL", "RENDA_ACIMA");
    }

    [Fact]
    public async Task Handle_MotivoDaVersao_TrazOQueOParecerCitaSemAJustificativaInterna()
    {
        CenarioDaConsultaDosCadastros cenario = new(DeQuemAvalia);
        MotivoDeDecisaoDoProcesso escolhido = cenario.Motivo(TipoMotivoDeDecisao.AnaliseDocumental, "RENDA_ACIMA");

        MotivoParaDecidirDto motivo = (await MotivosAsync(cenario, escolhido)).Single();

        motivo.Should().BeEquivalentTo(new { MotivoDeDecisaoId = escolhido.MotivoDeDecisaoOrigemId, Descricao = "Descrição de RENDA_ACIMA" });
        motivo.Tipo.Codigo.Should().Be("ANALISE_DOCUMENTAL");
        motivo.Sentido.Codigo.Should().Be("DESFAVORAVEL");
        JsonSerializer.Serialize(motivo).Should().NotContain("Justificativa interna");
    }

    private static async Task<IReadOnlyList<MotivoParaDecidirDto>> MotivosAsync(
        CenarioDaConsultaDosCadastros cenario, params MotivoDeDecisaoDoProcesso[] daVersao)
    {
        CadastroRecebido cadastro = cenario.Receber(cenario.Publicar(), cenario.Designacao);
        cenario.Motivos.ListarDaVersaoPublicadaAsync(cenario.Processo.ProcessoId, 1, Arg.Any<CancellationToken>()).Returns(daVersao);
        return (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!.MotivosDeDecisao;
    }

    private static async Task ConferirNaoEncontradoAsync(CenarioDaConsultaDosCadastros cenario, Result<CadastroAbertoDto> resultado)
    {
        resultado.Error.Should().Be(AvaliacaoDaConvocacaoErrors.NaoEncontrada());
        await cenario.Verificador.DidNotReceiveWithAnyArgs().ExigirAsync(default!, default, default);
    }
}
