namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CadastrosDaBanca;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DadosDaEtapa;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ObterCadastroDaBancaQueryHandlerTests
{
    private static readonly PermissaoSelecao[] DeQuemAvalia = [PermissaoSelecao.AvaliacoesAvaliar, PermissaoSelecao.AvaliacoesConsultar];

    [Fact]
    public async Task Handle_CadastroQueEstaComAPessoa_TrazOsCamposDaListaESemNadaADecidir()
    {
        CenarioDaConsultaDosCadastros cenario = new(DeQuemAvalia);
        CadastroRecebido cadastro = cenario.Receber(cenario.Publicar(), cenario.Designacao);

        CadastroAbertoDto aberto = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!;

        aberto.Should().BeEquivalentTo(SemConteudoAAnalisar(cenario, cadastro));
        JsonSerializer.Serialize(aberto, JsonSerializerOptions.Web).Should().NotContain("enviadoEm");
    }

    private static CadastroAbertoDto SemConteudoAAnalisar(CenarioDaConsultaDosCadastros cenario, CadastroRecebido cadastro) => new(
        cadastro.Avaliacao.Id, CenarioDaConsultaDosCadastros.NumeroDaInscricao, CenarioDaConsultaDosCadastros.NomeDaPessoa,
        new("LB_PPI", "LB_PPI"), new(cadastro.Encaminhamento.ChamadaId, CenarioDaConsultaDosCadastros.NumeroDaChamadaRecebida),
        "EM_ANALISE", true, new(cenario.Designacao!.Id, null),
        RevisaoDoCadastro.ETagDe(CenarioDaConsultaDosCadastros.VersaoDaLinha, cenario.ComprovantesDaLeitura(cadastro), null))
    {
        MotivosDeDecisao = [],
        ItensDeConferencia = [],
        Itens = [],
        DadosDeclarados = [],
        DadosCalculados = [],
        RespostasQueDispensaram = [],
        ImpedimentosDoParecer = [new(AvaliacaoDaConvocacaoErrorCodes.SemEnvio, AvaliacaoDaConvocacaoErrors.SemEnvio().Message)],
    };

    [Fact(DisplayName = "O cadastro aberto traz os documentos que a etapa analisa e o envio mais recente desta convocação")]
    public async Task Handle_CadastroComDocumentoExigido_TrazOItemEOEnvio()
    {
        CenarioDaConsultaDosCadastros cenario = new(DeQuemAvalia);
        cenario.Exigencias.Add(ExigenciaDaEtapaDeTeste.Exigir(cenario.Etapa.Id, ClassificacaoDeProtecao.Pessoal));
        CadastroRecebido cadastro = cenario.Receber(cenario.Publicar(), cenario.Designacao);
        DateTimeOffset enviadoEm = cenario.EnviarHabilitacao(cadastro.Encaminhamento.ConvocacaoId, "BAIXA");

        CadastroAbertoDto aberto = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!;

        aberto.EnviadoEm.Should().Be(enviadoEm);
        ItemDoCadastroDto item = aberto.Itens.Should().ContainSingle().Subject;
        (item.Exigencia.Id, item.Situacao.Codigo).Should().Be((cenario.Exigencias[0].DocumentoExigido!.Id, "NAO_ENTREGUE"));
    }

    [Fact(DisplayName = "O cadastro aberto traz o que a pessoa declarou e a exigência da etapa cita")]
    public async Task Handle_RespostaCitadaPelaExigencia_TrazODadoDeclarado()
    {
        CenarioDaConsultaDosCadastros cenario = new(DeQuemAvalia);
        cenario.Exigencias.Add(ExigenciaDaEtapaDeTeste.Exigir(cenario.Etapa.Id, ClassificacaoDeProtecao.Pessoal, (CenarioDosDadosAnalisados.RendaDeclarada, "BAIXA")));
        CadastroRecebido cadastro = cenario.Receber(cenario.Publicar(), cenario.Designacao);
        cenario.EnviarHabilitacao(cadastro.Encaminhamento.ConvocacaoId, "BAIXA");

        CadastroAbertoDto aberto = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!;

        DadoAnalisadoDto renda = aberto.DadosDeclarados.Should().ContainSingle().Subject.Itens.Should().ContainSingle().Subject;
        (renda.DadoCodigo, renda.SemAcesso, renda.Valor!.Value.GetString()).Should().Be((CenarioDosDadosAnalisados.RendaDeclarada, false, "BAIXA"));
    }

    [Fact(DisplayName = "O cadastro aberto traz a idade que a exigência da etapa cita, separada do que a pessoa declarou")]
    public async Task Handle_IdadeCitadaPelaExigencia_TrazODadoCalculado()
    {
        CenarioDaConsultaDosCadastros cenario = new(DeQuemAvalia);
        cenario.Processo.Responder(CenarioDosDadosAnalisados.Nascimento, "2008-06-15");
        cenario.Exigencias.Add(ExigenciaDaEtapaDeTeste.Exigir(cenario.Etapa.Id, ClassificacaoDeProtecao.Pessoal, (CenarioDosDadosAnalisados.FaixaEtaria, 18)));
        CadastroRecebido cadastro = cenario.Receber(cenario.Publicar(), cenario.Designacao);

        CadastroAbertoDto aberto = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!;

        aberto.DadosCalculados.Should().ContainSingle().Which.Itens.Should().ContainSingle().Which.DadoCodigo.Should().Be(CenarioDosDadosAnalisados.FaixaEtaria);
        aberto.DadosDeclarados.Should().BeEmpty();
    }

    [Fact(DisplayName = "Na análise documental, o cadastro aberto traz os nomes e o CPF completo, que não aparece na impressão nem nos impedimentos")]
    public async Task Handle_AnaliseDocumental_TrazQuemEAPessoa()
    {
        CadastroAbertoDto aberto = await AbrirComNomesECpfAsync(new CenarioDaConsultaDosCadastros(DeQuemAvalia));

        (aberto.NomeCivil, aberto.NomeSocial, aberto.Cpf).Should().Be(
            (PersonasDeTeste.NomeFernandaDrumond, PersonasDeTeste.NomeSocialFernandaDrumond, PersonasDeTeste.FernandaDrumond.Valor));
        aberto.ToString().Should().Be(nameof(CadastroAbertoDto));
        aberto.ImpedimentosDoParecer.Should().NotBeEmpty().And.OnlyContain(static impedimento => !impedimento.Mensagem.Contains("699"));
    }

    [Theory(DisplayName = "Na heteroidentificação e na biopsicossocial, o cadastro aberto traz os nomes, sem o CPF")]
    [InlineData(TipoDeBanca.Heteroidentificacao)]
    [InlineData(TipoDeBanca.AvaliacaoBiopsicossocial)]
    public async Task Handle_OutraBanca_SemCpf(TipoDeBanca tipo)
    {
        CenarioDaConsultaDosCadastros cenario = new(BancaQueAvaliaCadastrosDeTeste.Criar(tipo: tipo), DeQuemAvalia);

        CadastroAbertoDto aberto = await AbrirComNomesECpfAsync(cenario);

        (aberto.NomeCivil, aberto.NomeSocial).Should().Be((PersonasDeTeste.NomeFernandaDrumond, PersonasDeTeste.NomeSocialFernandaDrumond));
        JsonSerializer.Serialize(aberto, JsonSerializerOptions.Web).Should().NotContain("\"cpf\"").And.NotContain("***").And.NotContain("598.363");
    }

    private static async Task<CadastroAbertoDto> AbrirComNomesECpfAsync(CenarioDaConsultaDosCadastros cenario)
    {
        cenario.Processo.ComNomes(PersonasDeTeste.NomeFernandaDrumond, PersonasDeTeste.NomeSocialFernandaDrumond, desejaNomeSocial: true)
            .Responder(CenarioDosDadosAnalisados.Cpf, PersonasDeTeste.FernandaDrumond.Valor);
        CadastroRecebido cadastro = cenario.Receber(cenario.Publicar(), cenario.Designacao);
        return (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!;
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
    public async Task Handle_CadastroDeOutraPessoa_QuemAvaliaNaoAbreNemTemAcessoDecidido()
    {
        CenarioDaConsultaDosCadastros cenario = new(DeQuemAvalia);
        DesignacaoNaBanca outra = cenario.Designar(new("emissor-de-teste", "outra"));
        CadastroRecebido cadastro = cenario.Receber(cenario.Publicar(), outra);

        await ConferirNaoEncontradoAsync(cenario, await cenario.AbrirAsync(cadastro.Avaliacao.Id));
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
        await cenario.Envios.DidNotReceiveWithAnyArgs().ListarAsync(default!, default);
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

    [Fact(DisplayName = "O motivo de falta de envio dos documentos não é oferecido à banca; os demais são")]
    public async Task Handle_MotivoDeFaltaDeEnvio_NaoVaiABanca()
    {
        CenarioDaConsultaDosCadastros cenario = new(DeQuemAvalia);

        IReadOnlyList<MotivoParaDecidirDto> motivos = await MotivosAsync(cenario,
            cenario.Motivo(TipoMotivoDeDecisao.AnaliseDocumental, "NAO_ENVIOU", subclassificacao: "SEM_ENVIO"),
            cenario.Motivo(TipoMotivoDeDecisao.AnaliseDocumental, "DOCUMENTO_ILEGIVEL"));

        motivos.Select(static motivo => motivo.Codigo).Should().Equal("DOCUMENTO_ILEGIVEL");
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
