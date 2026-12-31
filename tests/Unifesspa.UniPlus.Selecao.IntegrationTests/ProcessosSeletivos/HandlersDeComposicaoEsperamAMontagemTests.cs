namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ApoioDoBloqueioDaBanca;

public sealed class HandlersDeComposicaoEsperamAMontagemTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Registrar_MontagemRetemTrava_EsperaERegistra(bool suplente)
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture.CreateDbContext, 10, suplente);
        VinculosDaBanca b = suplente ? await c.BancaDaEtapaAsync(TipoDeBanca.Heteroidentificacao) : c.Banca;
        DesignacaoNaBanca titular = suplente ? await c.DesignarAsync(b, new PessoaDaBanca("emissor", "titular"), FuncaoNaBanca.Integrante) : c.Presidencia;
        Guid? daPortaria = suplente ? (await c.IncluirNaPortariaAsync(new("emissor", "suplente"), b.BancaId)).Id : null;
        RegistrarSubstituicaoNaBancaCommand comando = new(c.ProcessoId, b.FaseId, b.EtapaId, b.BancaId, titular.Id, suplente ? new(null, daPortaria) : new(c.VicePresidencia.Id, null),
            new(CenarioDeDesignacaoParaAutorizacao.Inicio.AddDays(2), CenarioDeDesignacaoParaAutorizacao.Inicio.AddDays(4), "motivo"));
        await using TransacaoQueRetemBloqueios montagem = await ReterMontagemAsync(c, b);
        await using TransacaoQueRetemBloqueios registro = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        Task<(Result<Guid> Resposta, IEnumerable<object> Mensagens)> tarefa = MontarRegistro(registro, comando, Cifra()).Handle(comando, default);
        await AguardarBloqueioAsync(fixture.ConnectionString, registro.Contexto, pidBloqueador: PidDoBackend(montagem.Contexto));
        await montagem.ConfirmarAsync();
        (await tarefa.WaitAsync(EsperaMaxima)).Resposta.IsSuccess.Should().BeTrue();
        await registro.ConfirmarAsync();
        (await c.SubstituicoesDaBancaAsync(b.BancaId)).Should().Be(1);
    }

    [Fact]
    public async Task Antecipar_MontagemRetemTrava_EsperaEAntecipa()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        SubstituicaoNaBanca substituicao = await c.SubstituirAsync(c.Presidencia, c.VicePresidencia);
        await using TransacaoQueRetemBloqueios montagem = await ReterMontagemAsync(c, c.Banca);
        await using TransacaoQueRetemBloqueios operacao = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        Task<Result> tarefa = AnteciparAsync(operacao, c, substituicao.Id);
        await AguardarBloqueioAsync(fixture.ConnectionString, operacao.Contexto, pidBloqueador: PidDoBackend(montagem.Contexto));
        await montagem.ConfirmarAsync();
        (await tarefa.WaitAsync(EsperaMaxima)).IsSuccess.Should().BeTrue();
        await operacao.ConfirmarAsync();
        (await c.SubstituicaoAsync(substituicao.Id))!.EncerradaEm.Should().Be(CenarioDeDesignacaoParaAutorizacao.Inicio.AddDays(3));
    }

    [Fact]
    public async Task Revogar_MontagemRetemTrava_EsperaERevoga()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        await using TransacaoQueRetemBloqueios montagem = await ReterMontagemAsync(c, c.Banca);
        await using TransacaoQueRetemBloqueios operacao = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        Task<Result> tarefa = RevogarAsync(operacao, c, c.Banca, c.Presidencia.Id);
        await AguardarBloqueioAsync(fixture.ConnectionString, operacao.Contexto, pidBloqueador: PidDoBackend(montagem.Contexto));
        await montagem.ConfirmarAsync();
        (await tarefa.WaitAsync(EsperaMaxima)).IsSuccess.Should().BeTrue();
        await operacao.ConfirmarAsync();
        (await c.DesignacoesDaBancaAsync(c.Banca.BancaId)).Single(d => d.Id == c.Presidencia.Id).RevogadaEm.Should().NotBeNull();
    }

    [Fact]
    public async Task Confirmar_MontagemRetemTrava_EsperaEConfirma()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        VinculosDaBanca b = await c.BancaDaEtapaAsync();
        await c.IncluirEmMontagemAsync(b, new PessoaDaBanca("emissor", "nova"), FuncaoNaBanca.Presidencia);
        await using TransacaoQueRetemBloqueios montagem = await ReterMontagemAsync(c, b);
        await using TransacaoQueRetemBloqueios operacao = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        Task<Result> tarefa = ConfirmarAsync(operacao, c, b, CenarioDeDesignacaoParaAutorizacao.Inicio.AddDays(1));
        await AguardarBloqueioAsync(fixture.ConnectionString, operacao.Contexto, pidBloqueador: PidDoBackend(montagem.Contexto));
        await montagem.ConfirmarAsync();
        (await tarefa.WaitAsync(EsperaMaxima)).IsSuccess.Should().BeTrue();
        await operacao.ConfirmarAsync();
        (await c.DesignacoesDaBancaAsync(b.BancaId)).Single().DesignadaEm.Should().NotBeNull();
    }

    private async Task<TransacaoQueRetemBloqueios> ReterMontagemAsync(CenarioDeDesignacaoParaAutorizacao c, VinculosDaBanca b)
    {
        TransacaoQueRetemBloqueios montagem = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        (await Repositorio(montagem, EsperaMaxima).ObterParaAlterarComposicaoEmMontagemAsync(c.ProcessoId, b.FaseId, b.EtapaId, b.BancaId, default)).Should().NotBeNull();
        return montagem;
    }
}
