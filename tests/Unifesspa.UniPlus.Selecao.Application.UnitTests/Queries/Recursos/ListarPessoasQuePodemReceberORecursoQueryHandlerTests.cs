namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.Recursos;

using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Onde uma só pessoa decide, quem conduz a banca vê a quem pode passar o recurso: quem está em exercício, não tem inscrição no
/// processo e ainda não está com ele.
/// </summary>
public sealed class ListarPessoasQuePodemReceberORecursoQueryHandlerTests
{
    private readonly CenarioDaBancaQueJulga _cenario = CenarioDaBancaQueJulga.DeUmaSoPessoa(forma: "MANUAL");

    [Fact(DisplayName = "Com o recurso livre, vêm a presidência, a vice-presidência e os demais, com a designação e a função")]
    public async Task RecursoLivre_TodosEmExercicio() =>
        (await ListarAsync(_cenario)).Should().Equal(
            (_cenario.Presidencia.Id, "PRESIDENCIA"), (_cenario.Vice.Id, "VICE_PRESIDENCIA"), (_cenario.Integrante.Id, "INTEGRANTE"));

    [Fact(DisplayName = "Quem tem inscrição enviada no processo não é listado")]
    public async Task Inscrito_NaoVem()
    {
        _cenario.Inscricoes.TemInscricaoEnviadaAsync(
            Arg.Any<string>(), "vice", _cenario.Julgamento.ProcessoSeletivoId, Arg.Any<CancellationToken>()).Returns(true);

        (await ListarAsync(_cenario)).Select(static pessoa => pessoa.DesignacaoId)
            .Should().Equal(_cenario.Presidencia.Id, _cenario.Integrante.Id);
    }

    [Fact(DisplayName = "Quem já está com o recurso não é listado")]
    public async Task ComORecurso_NaoVem()
    {
        CenarioDaBancaQueJulga cenario = CenarioDaBancaQueJulga.DeUmaSoPessoa();
        cenario.Entregar(cenario.Integrante);

        (await ListarAsync(cenario)).Select(static pessoa => pessoa.DesignacaoId)
            .Should().Equal(cenario.Presidencia.Id, cenario.Vice.Id);
    }

    [Fact(DisplayName = "O substituído não é listado, e quem o substitui vem com a função dele e o próprio nome")]
    public async Task Substituicao_FuncaoExercida()
    {
        _cenario.Banca.Nomear("substituta", "Pessoa de Teste Substituta");
        DesignacaoNaBanca suplente = _cenario.Banca.Suplente("substituta");
        _cenario.Banca.Substituir(_cenario.Vice, suplente, 1, 5);
        _cenario.Designacoes.ListarEmExercicioAsync(default!, default, default)
            .ReturnsForAnyArgs([_cenario.Presidencia, _cenario.Integrante, suplente]);

        IReadOnlyList<PessoaQuePodeReceberORecursoDto> pessoas = (await _cenario.ListarPessoasAsync()).ValorEsperado();

        pessoas.Select(static pessoa => (pessoa.DesignacaoId, pessoa.Nome, pessoa.Funcao.Codigo)).Should().Equal(
            (_cenario.Presidencia.Id, null, "PRESIDENCIA"),
            (suplente.Id, "Pessoa de Teste Substituta", "VICE_PRESIDENCIA"),
            (_cenario.Integrante.Id, null, "INTEGRANTE"));
    }

    [Fact(DisplayName = "No julgamento decidido, ninguém é listado")]
    public async Task Decidido_Vazia()
    {
        CenarioDaBancaQueJulga cenario = CenarioDaBancaQueJulga.DeUmaSoPessoa();
        MotivoDeDecisaoDoProcesso motivo = cenario.Motivo(SentidoDoMotivo.Desfavoravel);
        cenario.Escolher(motivo);
        cenario.Entregar(cenario.Presidencia);
        (await cenario.RegistrarPropostaAsync()).ValorEsperado();
        (await cenario.DecidirAsync(motivo.MotivoDeDecisaoOrigemId)).ValorEsperado();

        (await ListarAsync(cenario)).Should().BeEmpty();
    }

    [Fact(DisplayName = "Onde a banca vota, ninguém é listado")]
    public async Task BancaQueVota_Vazia() => (await ListarAsync(new CenarioDaBancaQueJulga())).Should().BeEmpty();

    [Fact(DisplayName = "Quando o sistema não sabe aplicar a regra da banca, ninguém é listado")]
    public async Task RegraQueNaoSeAplica_Vazia()
    {
        CenarioDaBancaQueJulga cenario = new(RecursoContraAClassificacaoDoPsr.ComBancasDeRecurso(
            CenarioDoRecurso.BytesDoEdital(CenarioDoRecurso.Psr), Guid.CreateVersion7()));

        (await ListarAsync(cenario)).Should().BeEmpty();
    }

    [Fact(DisplayName = "O julgamento que não está com a banca não é encontrado, e ninguém é lido")]
    public async Task DeOutraBanca_NaoEncontrado()
    {
        (await _cenario.ListarPessoasAsync(Guid.CreateVersion7())).Errors.Should().ContainSingle()
            .Which.Error.Code.Should().Be(JulgamentoDeRecursoErrorCodes.JulgamentoNaoEncontrado);

        _cenario.Designacoes.ReceivedCalls().Should().BeEmpty();
        _cenario.Composicoes.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "Cada pessoa da resposta tem só a designação, o nome e a função")]
    public async Task Resposta_SoOsCamposPrevistos()
    {
        JsonArray resposta = JsonSerializer.SerializeToNode((await _cenario.ListarPessoasAsync()).ValorEsperado())!.AsArray();

        resposta.Should().HaveCount(3).And.AllSatisfy(static pessoa =>
            pessoa!.AsObject().Select(static campo => campo.Key).Should().BeEquivalentTo("DesignacaoId", "Nome", "Funcao"));
        resposta.ToJsonString().Should().NotContain("emissor");
    }

    private static async Task<IEnumerable<(Guid DesignacaoId, string Funcao)>> ListarAsync(CenarioDaBancaQueJulga cenario) =>
        (await cenario.ListarPessoasAsync()).ValorEsperado().Select(static pessoa => (pessoa.DesignacaoId, pessoa.Funcao.Codigo));
}
