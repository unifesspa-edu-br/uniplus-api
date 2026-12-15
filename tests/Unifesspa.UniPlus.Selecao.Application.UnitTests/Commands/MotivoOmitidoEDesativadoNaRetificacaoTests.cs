namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.PublicacaoDeTeste;

public sealed class MotivoOmitidoEDesativadoNaRetificacaoTests
{
    private const string Base = """{"cronograma":{"fases":[{"chave":"fase","inicio":"2026-01-01T00:00:00Z","fim":"2026-01-31T00:00:00Z"}]},"etapas":[{"chave":"etapa"}],"motivosDeDecisao":[{"faseChave":"fase","tipoDeDecisaoCodigo":"HOMOLOGACAO_DAS_INSCRICOES","codigo":"A"}]}""";
    private const string Fases = """{"cronograma":{"fases":[{"chave":"nova","tipoFaseCodigo":"NOVA","unidadeResponsavelCodigo":"CEPS","inicio":"2027-01-01T00:00:00Z","fim":"2027-01-10T00:00:00Z","tiposDeDecisao":["HOMOLOGACAO_DAS_INSCRICOES"],"publicacoesPrevistas":[{"atoCodigo":"RESULTADO_HOMOLOGACAO","papel":"DEFINITIVO"}],"bancasRequeridas":[{"chave":"banca","tipoBancaCodigo":"BANCA_HOMOLOGACAO_INSCRICOES","regraDeDeliberacao":{"modo":"COLEGIADA_COM_VOTACAO","integrantes":3,"suplentes":1,"quorum":2,"criterio":"MAIORIA_ABSOLUTA","desempate":"VOTO_DA_PRESIDENCIA","encerramento":"PRESIDENCIA_NO_QUORUM"}}],"regraDeHomologacao":{"resultadoAtoCodigo":"RESULTADO_HOMOLOGACAO","alternativas":[{"condicoes":[{"tipo":"RESULTADO_NO_RETORNO_DO_INEP","edicaoDoExame":2025,"motivoDesfavoravelCodigo":"Z"}]}]}},{"chave":"fase","inicio":"2026-01-01T00:00:00Z","fim":"2026-01-31T00:00:00Z"}]},"etapas":[{"chave":"etapa"}]}""";

    [Fact]
    public async Task Retificar_MotivoPublicadoOmitidoEFaseNovaSemMotivos_DevolveRecusas()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioComMotivoPublicado();
        JsonObject documento = JsonNode.Parse(Fases)!.AsObject();
        documento["cronograma"]!["fases"]![0]!.AsObject().Remove("regraDeHomologacao");
        RetificarProcessoSeletivoCommand comando = new(cenario.Processo.Id, PrecondicaoIfMatch.Curinga,
            documento.ToJsonString(), "Inclusão de fase", new EditalDeclarado("001/2026-R1", null, null, Guid.CreateVersion7(), null), NovoAto());

        (Result resposta, IEnumerable<object> eventos) = await cenario.Servicos.RetificarAsync(comando,
            EsquemaDoDocumentoDeTeste.ComFasesEEtapasPorChave(), JsonNode.Parse(Base)!.AsObject());

        resposta.IsSuccess.Should().BeFalse();
        resposta.Errors.Should().Contain(e => e.Field == "/motivosDeDecisao" && e.Error.Code == MotivoDeDecisaoErrorCodes.RetiradaAposPublicacao);
        resposta.Errors.Should().Contain(e => e.Error.Code == MotivoDeDecisaoErrorCodes.CoberturaInsuficiente);
        eventos.Should().BeEmpty();
    }

    private static CenarioDeRetificacaoPublicada CenarioComMotivoPublicado()
    {
        ProcessoSeletivo processo = DadoCitadoDeTeste.ProcessoQueColetaODado(comItemNovo: false);
        MotivoDeDecisao anterior = MotivoDeDecisao.Criar(new CamposDoMotivo("HOMOLOGACAO_DAS_INSCRICOES", "A", "Anterior", null, SentidoDoMotivo.Desfavoravel)).Value!;
        MotivoDeDecisaoDoProcesso escolhido = MotivoDeTeste.Escolhido(processo,
            LugarDaDecisao.DaFase(processo.CronogramaFases.Single().TipoFaseOrigemId), anterior);
        VersaoConfiguracao versao = Publicar(processo);
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.DaVersaoPublicada(processo, versao);
        ConfigurarFaseNova(cenario);
        cenario.Servicos.MotivosEscolhidos.ListarEscolhaAtualComOrigemAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns([new MotivoEscolhidoComOrigem(escolhido, anterior)]);
        return cenario;
    }

    private static void ConfigurarFaseNova(CenarioDeRetificacaoPublicada cenario)
    {
        cenario.ComCronogramaPublicadoIgualAoDoProcesso();
        cenario.Servicos.TiposDeAto.ComQualquerTipoDeclarado();
        cenario.ComUnidadesVivas(cenario.Processo.CronogramaFases.Single().UnidadeResponsavel!,
            new UnidadeResponsavelSnapshot(CenarioDoRascunho.Ceps.Id, "CEPS", "CEPS", "Centro de Processos Seletivos"));
        cenario.Servicos.CadastrosDaRetificacao.TiposFase.ListarVivasPorCodigosAsync(default!, default).ReturnsForAnyArgs(
            [new TipoFaseView(Guid.CreateVersion7(), "NOVA", "Nova", null, false, false, null, false, false, false, "NO_EDITAL")]);
        cenario.Servicos.CadastrosDaRetificacao.TiposDeBanca.ListarVivosPorCodigosAsync(default!, default).ReturnsForAnyArgs(
            [new TipoBancaView(Guid.CreateVersion7(), TipoDeBanca.HomologacaoDasInscricoes, "Banca", null, null, PapelDaBanca.AvaliaOMerito, false, false, [TipoMotivoDeDecisao.HomologacaoDasInscricoes])]);
    }

    [Fact]
    public async Task Retificar_MotivoPublicadoOmitidoEDesativadoEmFaseNova_ApontaMotivoEnviado()
    {
        ProcessoSeletivo processo = DadoCitadoDeTeste.ProcessoQueColetaODado(comItemNovo: false);
        MotivoDeDecisao anterior = MotivoDeDecisao.Criar(new CamposDoMotivo("HOMOLOGACAO_DAS_INSCRICOES", "A", "Anterior", null, SentidoDoMotivo.Desfavoravel)).Value!;
        MotivoDeDecisaoDoProcesso escolhido = MotivoDeTeste.Escolhido(processo,
            LugarDaDecisao.DaFase(processo.CronogramaFases.Single().TipoFaseOrigemId), anterior);
        VersaoConfiguracao versao = Publicar(processo);
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.DaVersaoPublicada(processo, versao);
        cenario.ComCronogramaPublicadoIgualAoDoProcesso();
        cenario.Servicos.TiposDeAto.ComQualquerTipoDeclarado();
        cenario.ComUnidadesVivas(cenario.Processo.CronogramaFases.Single().UnidadeResponsavel!,
            new UnidadeResponsavelSnapshot(CenarioDoRascunho.Ceps.Id, "CEPS", "CEPS", "Centro de Processos Seletivos"));
        cenario.Servicos.CadastrosDaRetificacao.TiposFase.ListarVivasPorCodigosAsync(default!, default).ReturnsForAnyArgs(
            [new TipoFaseView(Guid.CreateVersion7(), "NOVA", "Nova", null, false, false, null, false, false, false, "NO_EDITAL")]);
        cenario.Servicos.CadastrosDaRetificacao.TiposDeBanca.ListarVivosPorCodigosAsync(default!, default).ReturnsForAnyArgs(
            [new TipoBancaView(Guid.CreateVersion7(), TipoDeBanca.HomologacaoDasInscricoes, "Banca", null, null, PapelDaBanca.AvaliaOMerito, false, false, [TipoMotivoDeDecisao.HomologacaoDasInscricoes])]);
        MotivoDeDecisao desativado = MotivoDeDecisao.Criar(new CamposDoMotivo("HOMOLOGACAO_DAS_INSCRICOES", "Z", "Desativado", null, SentidoDoMotivo.Desfavoravel)).Value!;
        desativado.Desativar();
        cenario.Servicos.MotivosEscolhidos.ListarEscolhaAtualComOrigemAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns([new MotivoEscolhidoComOrigem(escolhido, anterior)]);
        cenario.Servicos.CadastrosDaRetificacao.Motivos.ListarPorCodigosAsync(default!, default).ReturnsForAnyArgs([desativado]);
        string documento = Fases[..^1] + ",\"motivosDeDecisao\":[{\"faseChave\":\"nova\",\"tipoDeDecisaoCodigo\":\"HOMOLOGACAO_DAS_INSCRICOES\",\"codigo\":\"Z\"}]}";
        RetificarProcessoSeletivoCommand comando = new(cenario.Processo.Id, PrecondicaoIfMatch.Curinga,
            documento, "Inclusão de fase", new EditalDeclarado("001/2026-R1", null, null, Guid.CreateVersion7(), null), NovoAto());

        (Result resposta, IEnumerable<object> eventos) = await cenario.Servicos.RetificarAsync(comando,
            EsquemaDoDocumentoDeTeste.ComFasesEEtapasPorChave(), JsonNode.Parse(Base)!.AsObject());

        resposta.Errors.Should().Contain(e => e.Field == "/motivosDeDecisao" && e.Error.Code == MotivoDeDecisaoErrorCodes.RetiradaAposPublicacao);
        resposta.Errors.Should().Contain(e => e.Field == "/motivosDeDecisao/0" && e.Error.Code == MotivoDeDecisaoErrorCodes.MotivoDesativado);
        eventos.Should().BeEmpty();
    }
}
