namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static SalvarCorrecaoFormaTests;
using static SalvarDeTeste;

public sealed class SalvarCorrecaoComGrupoVazioTests
{
    [Fact]
    public async Task Handle_GrupoVazioEmFormularioEncerradoEAlteracaoEmOutro_AceitaSemMarcarFormularioEncerrado()
    {
        Cenario cenario = CenarioComGrupoVazio();
        InscricaoRequest pedido = new(null, new Dictionary<string, JsonElement> { ["PREFERENCIA_TESTE"] = JsonSerializer.SerializeToElement("BRANCA") }, null, null);
        Result<InscricaoDto> resultado = await SalvarAsync(cenario, pedido);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        cenario.Correcoes.FormulariosComConteudoAlterado.Should().NotContain("INSCRICAO");
        cenario.Correcoes.FormulariosComConteudoAlterado.Should().Contain("ESCOLHAS");
    }

    [Fact]
    public async Task Handle_OcorrenciaEmGrupoVazioDeFormularioEncerrado_RecusaPorPrazo()
    {
        Cenario cenario = CenarioComGrupoVazio();
        Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricaoInput>> grupos = new()
        { ["FAMILIA"] = [new("membro-1", new Dictionary<string, JsonElement>())] };
        Result<InscricaoDto> resultado = await SalvarAsync(cenario, new InscricaoRequest(null, null, grupos, null));
        resultado.Errors.Should().Contain(e => e.Error.Code == FormularioProcessoErrorCodes.EnvioForaDoPrazo);
        cenario.Correcoes.FormulariosComConteudoAlterado.Should().Contain("INSCRICAO");
    }

    private static Cenario CenarioComGrupoVazio()
    {
        ProcessoSeletivo processo = CriarProcesso();
        AcrescentarFormularioDeEscolha(processo);
        VersaoConfiguracao versao = DivulgacaoDeTeste.VersaoSemReferenciaTemporal(ProcessoId);
        ConfiguracaoPublicada configuracao = DivulgacaoDeTeste.ConfiguracaoDe(processo);
        configuracao.Coleta.Formularios.Single(f => f.Codigo.Valor == "INSCRICAO")
            .DeclararPrazoDeEnvio(new JanelaDeTempo(null, DivulgacaoDeTeste.DentroDoPeriodo.AddDays(-1)));
        RespostasAdmitidas admitidas = ContextoDaVersaoFixadaResolver.Admitidas(configuracao);
        Inscricao inscricao = InscricaoEnviadaDeTeste.Enviar(Inscricao.Iniciar(ProcessoId, PersonasDeTeste.KevinCarvalho, "conta-1", "https://issuer", versao.Id, admitidas).Value!);
        Cenario cenario = PrepararRepositorios(ComGrupoVazio(inscricao, admitidas), versao, configuracao, admitidas);
        ConfigurarOpcoesCongeladas(cenario, versao);
        return ComCorrecaoRelida(cenario);
    }

    private static Inscricao ComGrupoVazio(Inscricao inscricao, RespostasAdmitidas admitidas)
    {
        FormularioDaInscricao original = inscricao.Formulario;
        PreenchimentoDoCandidato preenchimento = original.Preenchimento.ComGrupos(
            new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> { ["FAMILIA"] = [] });
        FormularioDaInscricao formulario = FormularioDaInscricao.Reidratar(original.VersaoFormularioId, preenchimento,
            original.Derivados, admitidas.Definicoes, admitidas.Formularios);
        return Inscricao.Reidratar(inscricao.Id, inscricao.ProcessoSeletivoId, inscricao.Titular, inscricao.Estado, formulario,
            inscricao.Revisao, new DatasDeGravacaoDaInscricao(inscricao.CreatedAt, inscricao.UpdatedAt));
    }

    private static Cenario ComCorrecaoRelida(Cenario cenario)
    {
        FormularioDaInscricao original = cenario.Inscricao.Formulario;
        PreenchimentoDoCandidato semGrupo = original.Preenchimento.ComGrupos(new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>());
        FormularioDaInscricao relido = FormularioDaInscricao.Reidratar(original.VersaoFormularioId, semGrupo, original.Derivados,
            original.DefinicoesDasRespostas, original.FormulariosDasRespostas);
        Dictionary<string, Guid> ids = new() { ["INSCRICAO"] = Guid.NewGuid(), ["ESCOLHAS"] = Guid.NewGuid() };
        CorrecoesDaInscricao temporarias = new(cenario.Inscricao.Id, ids, []);
        temporarias.MarcarRetirada("INSCRICAO", Guid.NewGuid(), relido);
        CorrecoesDaInscricao persistidas = new(cenario.Inscricao.Id, ids, temporarias.Todas);
        cenario.Repositorio.ObterDaInscricaoAsync(cenario.Inscricao.Id, Arg.Any<CancellationToken>()).Returns(persistidas);
        return cenario with { Correcoes = persistidas };
    }
}
