namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApoioDaColetaDeDados;
using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CenarioDaAplicacaoDoModeloDeFormulario;

public sealed class OpcoesDoDocumentoDeIdentificacaoTests
{
    [Fact]
    public async Task Handle_SomenteDocumentoComOpcoes_RepoeOsDemais()
    {
        ProcessoSeletivo processo = ProcessoComInscricao();
        Result resultado = await DefinirNaInscricaoAsync(NovosMocks(processo, processo.Id), processo, [ItemComOpcoesBuilder.Criar("DOCUMENTO_IDENTIFICACAO", "RG", "CIN")]);
        resultado.IsSuccess.Should().BeTrue(string.Join("; ", resultado.Errors.Select(static e => $"{e.Field}: {e.Error.Code}")));
        processo.DadosColetados.Select(static f => f.DadoCodigo).Should().Contain(ConjuntoBasicoDaInscricao.Dados);
        Opcoes(processo).Should().BeEquivalentTo("RG", "CIN");
    }

    [Fact]
    public async Task Aplicar_ModeloComOpcaoRetiradaEReincluida_AtualizaFormulario()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        Result<AplicacaoDeModeloDto> primeira = await cenario.AplicarAsync(Modelo(PapelDoFormularioDeTeste.Inscricao, [ItemComOpcoesBuilder.Criar("DOCUMENTO_IDENTIFICACAO", "RG", "CIN")]));
        primeira.IsSuccess.Should().BeTrue(primeira.Error?.Message);
        Opcoes(cenario.Processo).Should().BeEquivalentTo("RG", "CIN");
        Result<AplicacaoDeModeloDto> retirada = await cenario.AplicarAsync(Modelo(PapelDoFormularioDeTeste.Inscricao, [ItemComOpcoesBuilder.Criar("DOCUMENTO_IDENTIFICACAO", "RG")]));
        retirada.IsSuccess.Should().BeTrue(retirada.Error?.Message);
        Opcoes(cenario.Processo).Should().Equal("RG");
        Result<AplicacaoDeModeloDto> reinclusao = await cenario.AplicarAsync(Modelo(PapelDoFormularioDeTeste.Inscricao, [ItemComOpcoesBuilder.Criar("DOCUMENTO_IDENTIFICACAO", "RG", "CIN")]));
        reinclusao.IsSuccess.Should().BeTrue(reinclusao.Error?.Message);
        Opcoes(cenario.Processo).Should().BeEquivalentTo("RG", "CIN");
    }

    [Fact]
    public async Task Submeter_AposRetirarOpcaoDoModelo_RecusaRetiradaEAceitaMantida()
    {
        CenarioDaAplicacaoDoModeloDeFormulario aplicacao = new();
        (await aplicacao.AplicarAsync(Modelo(PapelDoFormularioDeTeste.Inscricao, [ItemComOpcoesBuilder.Criar("DOCUMENTO_IDENTIFICACAO", "RG", "CIN")]))).IsSuccess.Should().BeTrue();
        (await aplicacao.AplicarAsync(Modelo(PapelDoFormularioDeTeste.Inscricao, [ItemComOpcoesBuilder.Criar("DOCUMENTO_IDENTIFICACAO", "RG")]))).IsSuccess.Should().BeTrue();
        (VersaoConfiguracao, ConfiguracaoPublicada, VersaoTermoEscolhida) configuracao = ConfiguracaoParaEnvio(aplicacao.Processo);
        CenarioDoEnvioDeTeste retirada = new(PersonasDeTeste.FernandaDrumond, configuracao);
        Result<ReciboDaInscricaoDto> recusada = await retirada.SubmeterAsync(Pedido(retirada, "CIN"));
        recusada.IsSuccess.Should().BeFalse();
        recusada.Errors.Should().Contain(e => e.Field == "DOCUMENTO_IDENTIFICACAO" && e.Error.Code == InscricaoErrorCodes.RespostaInvalida);
        CenarioDoEnvioDeTeste mantida = new(PersonasDeTeste.FernandaDrumond, configuracao);
        Result<ReciboDaInscricaoDto> aceita = await mantida.SubmeterAsync(Pedido(mantida, "RG"));
        aceita.IsSuccess.Should().BeTrue(string.Join("; ", aceita.Errors.Select(static e => $"{e.Field}: {e.Error.Code}")));
    }

    private static (VersaoConfiguracao, ConfiguracaoPublicada, VersaoTermoEscolhida) ConfiguracaoParaEnvio(ProcessoSeletivo processo)
    {
        (VersaoConfiguracao versao, ConfiguracaoPublicada baseConfiguracao, VersaoTermoEscolhida termo) = FormularioDoEnvioDeTeste.MontarVersaoComItemObrigatorioETermo();
        ColetaDeclarada coleta = new([.. processo.DadosColetados], [.. processo.GruposColetados], [.. processo.Formularios], [], [], [], null);
        CronogramaDeclarado cronograma = new(ConfiguracaoPublicadaDeTeste.Localidade, null, [.. processo.CronogramaFases]);
        ConfiguracaoPublicada configuracao = new(cronograma, baseConfiguracao.Avaliacao, baseConfiguracao.Vagas,
            baseConfiguracao.Exigencias, coleta, baseConfiguracao.DivulgacaoETaxa, null);
        return (versao, configuracao, termo);
    }

    private static InscricaoRequest Pedido(CenarioDoEnvioDeTeste cenario, string documento)
    {
        Dictionary<string, JsonElement> respostas = FormularioDoEnvioDeTeste.RespostasDoConjuntoBasico(cenario.Cpf);
        respostas["DOCUMENTO_IDENTIFICACAO"] = JsonSerializer.SerializeToElement(documento);
        if (documento == "CIN")
        {
            foreach (string campo in new[] { "RG_NUMERO", "RG_ORGAO_EMISSOR", "RG_UF", "RG_DATA_EMISSAO" }) respostas.Remove(campo);
            respostas["DOCUMENTO_IDENTIFICACAO_ORGAO_EMISSOR"] = JsonSerializer.SerializeToElement("Órgão fictício");
            respostas["DOCUMENTO_IDENTIFICACAO_UF"] = JsonSerializer.SerializeToElement("PA");
            respostas["DOCUMENTO_IDENTIFICACAO_DATA_EMISSAO"] = JsonSerializer.SerializeToElement("2010-01-01");
            respostas["CIN_VALIDADE_INDETERMINADA"] = JsonSerializer.SerializeToElement(true);
        }
        return new(FormularioDoEnvioDeTeste.OfertaDo(cenario.Configuracao), respostas);
    }


    [Fact]
    public async Task Aplicar_RetirarOpcoes_ApresentaRestantesERecusaEnvioDaRetirada()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        string[] todas = ["RG", "CIN", "CNH", "CARTEIRA_DE_TRABALHO", "CARTEIRA_CONSELHO_PROFISSIONAL", "PASSAPORTE", "IDENTIDADE_FUNCIONAL", "IDENTIDADE_MILITAR"];
        string[] restantes = ["RG", "CIN", "CARTEIRA_CONSELHO_PROFISSIONAL", "PASSAPORTE", "IDENTIDADE_FUNCIONAL"];
        (await cenario.AplicarAsync(Modelo(PapelDoFormularioDeTeste.Inscricao, [ItemComOpcoesBuilder.Criar("DOCUMENTO_IDENTIFICACAO", todas)]))).IsSuccess.Should().BeTrue();
        (await cenario.AplicarAsync(Modelo(PapelDoFormularioDeTeste.Inscricao, [ItemComOpcoesBuilder.Criar("DOCUMENTO_IDENTIFICACAO", restantes)]))).IsSuccess.Should().BeTrue();
        await ConferirApresentacaoAsync(cenario.Processo, restantes);
        await ConferirRecusaNoEnvioAsync(cenario.Processo);
    }

    private static async Task ConferirApresentacaoAsync(ProcessoSeletivo processo, string[] restantes)
    {
        IProcessoSeletivoRepository repositorio = Substitute.For<IProcessoSeletivoRepository>();
        repositorio.ObterComConfiguracaoAsync(processo.Id, Arg.Any<CancellationToken>()).Returns(processo);
        IDadoCandidatoReader catalogo = Substitute.For<IDadoCandidatoReader>();
        catalogo.ListarAsync(Arg.Any<CancellationToken>()).Returns(CatalogoDoConjuntoBasico.Dados);
        Result<FormularioApresentadoDoProcessoDto> apresentado = await ObterFormularioApresentadoDoRascunhoQueryHandler.Handle(
            new ObterFormularioApresentadoDoRascunhoQuery(processo.Id, FormularioDeTeste.CodigoDaInscricao), repositorio, catalogo, new ResolvedorFusoDeTeste(), CancellationToken.None);
        apresentado.IsSuccess.Should().BeTrue(apresentado.Error?.Message);
        Dictionary<string, JsonElement> respostas = new() { ["NACIONALIDADE"] = JsonSerializer.SerializeToElement("NATO") };
        AvaliacaoFormulario avaliacao = apresentado.Value!.Formulario.Regras.Avaliar(EntradaAvaliacaoFormulario.SoComRespostas(respostas)).Value!;
        avaliacao.Itens.Single(static i => i.DadoCodigo == "DOCUMENTO_IDENTIFICACAO").Opcoes!.Codigos.Should().BeEquivalentTo(restantes);
    }

    private static async Task ConferirRecusaNoEnvioAsync(ProcessoSeletivo processo)
    {
        (VersaoConfiguracao, ConfiguracaoPublicada, VersaoTermoEscolhida) versao = FormularioDoEnvioDeTeste.MontarVersaoComItemObrigatorioETermo(ajustar: destino =>
        {
            Result definicao = destino.DefinirItens([.. processo.DadosColetados, CriarApelido(processo)]);
            definicao.IsSuccess.Should().BeTrue(string.Join("; ", definicao.Errors.Select(static e => $"{e.Field}: {e.Error.Code}: {e.Error.Message}")));
        });
        CenarioDoEnvioDeTeste cenario = new(PersonasDeTeste.FernandaDrumond, versao);
        Dictionary<string, JsonElement> respostas = new(cenario.Pedido.Respostas!, StringComparer.Ordinal)
        {
            ["DOCUMENTO_IDENTIFICACAO"] = JsonSerializer.SerializeToElement("CNH"),
        };
        Result<ReciboDaInscricaoDto> resultado = await cenario.SubmeterAsync(cenario.Pedido with { Respostas = respostas });
        resultado.IsFailure.Should().BeTrue();
        resultado.Errors.Should().Contain(static e => e.Field == "DOCUMENTO_IDENTIFICACAO" && e.Error.Code == "Inscricao.RespostaInvalida");
    }

    private static DadoColetado CriarApelido(ProcessoSeletivo processo) =>
        DadoColetadoDeTeste.Como(FormularioDoEnvioDeTeste.ItemApelidoObrigatorio())
            .NaOrdem(processo.DadosColetados.Max(static dado => dado.Ordem) + 1)
            .Construir();

    private static IReadOnlyCollection<string> Opcoes(ProcessoSeletivo processo) =>
        processo.DadosColetados.Single(static f => f.DadoCodigo == "DOCUMENTO_IDENTIFICACAO")
            .Restricoes.OfType<OpcoesPermitidas>().Single().Entradas.Single().Valores;
}
