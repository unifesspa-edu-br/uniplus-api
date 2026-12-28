namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Portarias;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.Portarias;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ApoioDoBloqueioDaBanca;

/// <summary>Inclusões e retiradas da mesma pessoa ao mesmo tempo, na mesma portaria ou em portarias diferentes.</summary>
public sealed class ConcorrenciaDaInclusaoNaPortariaTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact(DisplayName = "Duas inclusões da mesma pessoa na portaria: a segunda espera e recebe que ela já consta")]
    public async Task Incluir_MesmaPessoaNaMesmaPortaria_SegundaRecebeJaConsta()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        PortariaDeDesignacao portaria = await NovaPortariaAsync(c, "PORTARIA 2/2025");
        TermoEnviadoNaInclusao primeiroTermo = await ApoioDaPortariaConcorrente.TermoAbertoAsync(c.Contexto, portaria);
        TermoEnviadoNaInclusao segundoTermo = await ApoioDaPortariaConcorrente.TermoAbertoAsync(c.Contexto, portaria);
        await using TransacaoQueRetemBloqueios primeira = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        (await IncluirAsync(primeira, portaria, primeiroTermo)).IsSuccess.Should().BeTrue();
        await using TransacaoQueRetemBloqueios segunda = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);

        Task<Result<PessoaIncluidaDto>> espera = IncluirAsync(segunda, portaria, segundoTermo);
        await ConfirmarQuandoEsperadaAsync(primeira, segunda);

        (await espera.WaitAsync(EsperaMaxima)).Errors.Select(e => e.Error.Code).Should().Equal(PortariaErrorCodes.PessoaJaConsta);
        (await ApoioDaPortariaConcorrente.LerAsync(c.Contexto, portaria.Id)).Pessoas.Should().ContainSingle();
    }

    [Fact(DisplayName = "A mesma pessoa incluída ao mesmo tempo em duas portarias entra nas duas, com um só contato")]
    public async Task Incluir_MesmaPessoaEmDuasPortarias_GravaUmSoContato()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        (PortariaDeDesignacao uma, TermoEnviadoNaInclusao termoDeUma) = await PortariaComTermoAbertoAsync(c, "PORTARIA 2/2025");
        (PortariaDeDesignacao outra, TermoEnviadoNaInclusao termoDaOutra) = await PortariaComTermoAbertoAsync(c, "PORTARIA 3/2025");
        await using TransacaoQueRetemBloqueios primeira = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        (await IncluirAsync(primeira, uma, termoDeUma)).IsSuccess.Should().BeTrue();
        await using TransacaoQueRetemBloqueios segunda = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        Task<Result<PessoaIncluidaDto>> espera = IncluirAsync(segunda, outra, termoDaOutra);
        await ConfirmarQuandoEsperadaAsync(primeira, segunda);
        (await espera.WaitAsync(EsperaMaxima)).IsSuccess.Should().BeTrue();
        await segunda.ConfirmarAsync();
        (await ContatosAsync(c)).Should().Be(1);
    }

    [Fact(DisplayName = "Quem retira a pessoa espera a outra portaria que aproveita o termo dela, e o termo fica")]
    public async Task Retirar_DuranteOAproveitamentoDoTermo_OTermoFica()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        (PortariaDeDesignacao origem, PessoaDaPortaria pessoa) = await PortariaComPessoaAsync(c);
        PortariaDeDesignacao destino = await NovaPortariaAsync(c, "PORTARIA 3/2025");
        await using TransacaoQueRetemBloqueios inclusao = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        (await IncluirAsync(inclusao, destino, termo: null)).IsSuccess.Should().BeTrue();
        await using TransacaoQueRetemBloqueios retirada = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        Task<(Result Resposta, IEnumerable<object> Mensagens)> espera = RetirarAsync(retirada, origem, pessoa.Id);
        await ConfirmarQuandoEsperadaAsync(inclusao, retirada);
        (await espera.WaitAsync(EsperaMaxima)).Resposta.IsSuccess.Should().BeTrue();
        await retirada.ConfirmarAsync();

        (await ApoioDaPortariaConcorrente.LerAsync(c.Contexto, destino.Id)).Pessoas.Should().ContainSingle()
            .Which.TermoId.Should().Be(pessoa.TermoId);
        (await ExisteTermoAsync(c, pessoa.TermoId)).Should().BeTrue();
    }

    [Fact(DisplayName = "Quem aproveita o termo espera a retirada que o apaga e passa a exigir o arquivo")]
    public async Task Incluir_DuranteARetiradaQueApagaOTermo_ExigeOArquivo()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        (PortariaDeDesignacao origem, PessoaDaPortaria pessoa) = await PortariaComPessoaAsync(c);
        PortariaDeDesignacao destino = await NovaPortariaAsync(c, "PORTARIA 3/2025");
        await using TransacaoQueRetemBloqueios retirada = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        (await RetirarAsync(retirada, origem, pessoa.Id)).Resposta.IsSuccess.Should().BeTrue();
        await using TransacaoQueRetemBloqueios inclusao = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);

        Task<Result<PessoaIncluidaDto>> espera = IncluirAsync(inclusao, destino, termo: null);
        await ConfirmarQuandoEsperadaAsync(retirada, inclusao);

        (await espera.WaitAsync(EsperaMaxima)).Errors.Select(e => e.Error.Code).Should().Equal(PortariaErrorCodes.TermoObrigatorio);
        (await ExisteTermoAsync(c, pessoa.TermoId)).Should().BeFalse();
        (await ApoioDaPortariaConcorrente.LerAsync(c.Contexto, origem.Id)).Pessoas.Should().BeEmpty();
    }

    [Fact(DisplayName = "Quem retira a pessoa espera a inclusão dela em outra portaria, e o contato fica")]
    public async Task Retirar_DuranteAInclusaoEmOutraPortaria_OContatoFica()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        (PortariaDeDesignacao origem, Guid pessoaId) = await IncluidaPeloCasoDeUsoAsync(c);
        PortariaDeDesignacao destino = await NovaPortariaAsync(c, "PORTARIA 3/2025");
        TermoEnviadoNaInclusao termo = await ApoioDaPortariaConcorrente.TermoAbertoAsync(c.Contexto, destino);
        await using TransacaoQueRetemBloqueios inclusao = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        (await IncluirAsync(inclusao, destino, termo)).IsSuccess.Should().BeTrue();
        await using TransacaoQueRetemBloqueios retirada = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);

        Task<(Result Resposta, IEnumerable<object> Mensagens)> espera = RetirarAsync(retirada, origem, pessoaId);
        await ConfirmarQuandoEsperadaAsync(inclusao, retirada);
        (await espera.WaitAsync(EsperaMaxima)).Resposta.IsSuccess.Should().BeTrue();
        await retirada.ConfirmarAsync();

        (await ContatosAsync(c)).Should().Be(1);
    }

    [Fact(DisplayName = "A alteração de contato durante a última retirada da pessoa é recusada e não recria o contato")]
    public async Task AlterarContato_DuranteAUltimaRetirada_NaoRecriaOContato()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        (PortariaDeDesignacao origem, Guid pessoaId) = await IncluidaPeloCasoDeUsoAsync(c);
        await using TransacaoQueRetemBloqueios retirada = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        (await RetirarAsync(retirada, origem, pessoaId)).Resposta.IsSuccess.Should().BeTrue();
        await using TransacaoQueRetemBloqueios alteracao = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        Task<Result> espera = ApoioDaPortariaConcorrente.AlteracaoDeContato(alteracao).Handle(
            new(origem.ProcessoSeletivoId, origem.Id, pessoaId, "(94) 98888-0000", "maria@exemplo.test"), default);
        await ConfirmarQuandoEsperadaAsync(retirada, alteracao);

        (await espera.WaitAsync(EsperaMaxima)).Errors.Select(e => e.Error.Code).Should().Equal(PortariaErrorCodes.PessoaRetirada);
        (await ContatosAsync(c)).Should().Be(0);
    }

    [Fact(DisplayName = "Quem retira a pessoa que outro pedido passou para outra análise recebe o conflito e a pessoa fica")]
    public async Task Retirar_DepoisDeAPessoaMudarDeAnalise_RecebeConflito()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        (PortariaDeDesignacao portaria, PessoaDaPortaria pessoa) = await PortariaDeDuasAnalisesAsync(c);
        await using TransacaoQueRetemBloqueios mudanca = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        await PassarParaAAnaliseAsync(mudanca, portaria, pessoa, c.Banca.BancaId);
        await using TransacaoQueRetemBloqueios retirada = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);

        Task<(Result Resposta, IEnumerable<object> Mensagens)> espera = RetirarAsync(retirada, portaria, pessoa.Id);
        await ConfirmarQuandoEsperadaAsync(mudanca, retirada);

        (await espera.WaitAsync(EsperaMaxima)).Resposta.Error!.Code.Should().Be(ConcorrenciaErrorCodes.Conflito);
        PessoaDaPortaria gravada = (await ApoioDaPortariaConcorrente.LerAsync(c.Contexto, portaria.Id)).Pessoas.Should()
            .ContainSingle().Subject;
        (gravada.Retirada, gravada.AnaliseId).Should().Be((false, c.Banca.BancaId));
    }

    private static async Task<(PortariaDeDesignacao Portaria, PessoaDaPortaria Pessoa)> PortariaDeDuasAnalisesAsync(
        CenarioDeDesignacaoParaAutorizacao c)
    {
        Guid daEtapa = (await c.BancaDaEtapaAsync()).BancaId;
        PortariaDeDesignacao portaria = await PortariasNoBancoDeTeste.CadastrarAsync(
            c.Contexto, c.ProcessoId, "PORTARIA 2/2025", daEtapa, c.Banca.BancaId);
        PessoaDaPortaria pessoa = await PortariasNoBancoDeTeste.IncluirNaAnaliseAsync(
            c.Contexto, portaria.Id, new("emissor", "conta-a"), daEtapa);
        return (portaria, pessoa);
    }

    // Retirada e nova inclusão no mesmo registro, sem confirmar: o outro pedido ainda lê a análise anterior.
    private static async Task PassarParaAAnaliseAsync(
        TransacaoQueRetemBloqueios t, PortariaDeDesignacao portaria, PessoaDaPortaria pessoa, Guid analiseId)
    {
        PortariaDeDesignacao travada = (await ApoioDaPortariaConcorrente.Portarias(t.Contexto)
            .ObterParaAlteracaoAsync(portaria.ProcessoSeletivoId, portaria.Id, default))!;
        travada.Retirar(pessoa.Id, new("emissor", "outra-unidade"), DateTimeOffset.UtcNow);
        travada.Incluir(new(pessoa.Pessoa with { }, pessoa.TermoId!.Value, analiseId, new("emissor", "outra-unidade"), DateTimeOffset.UtcNow))
            .IsSuccess.Should().BeTrue();
        await t.Contexto.SaveChangesAsync();
    }

    private async Task<(PortariaDeDesignacao Portaria, Guid PessoaId)> IncluidaPeloCasoDeUsoAsync(CenarioDeDesignacaoParaAutorizacao c)
    {
        PortariaDeDesignacao portaria = await NovaPortariaAsync(c, "PORTARIA 2/2025");
        TermoEnviadoNaInclusao termo = await ApoioDaPortariaConcorrente.TermoAbertoAsync(c.Contexto, portaria);
        await using TransacaoQueRetemBloqueios t = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        Guid pessoaId = (await IncluirAsync(t, portaria, termo)).Value!.Id;
        await t.ConfirmarAsync();
        return (portaria, pessoaId);
    }

    private async Task ConfirmarQuandoEsperadaAsync(TransacaoQueRetemBloqueios quemRetem, TransacaoQueRetemBloqueios quemEspera)
    {
        await AguardarBloqueioAsync(fixture.ConnectionString, quemEspera.Contexto, pidBloqueador: PidDoBackend(quemRetem.Contexto));
        await quemRetem.ConfirmarAsync();
    }

    private static Task<int> ContatosAsync(CenarioDeDesignacaoParaAutorizacao c) =>
        c.Contexto.Set<ContatoParaPortariaRecord>().AsNoTracking().CountAsync(contato => contato.ProcessoSeletivoId == c.ProcessoId);

    private static async Task<PortariaDeDesignacao> NovaPortariaAsync(CenarioDeDesignacaoParaAutorizacao c, string numero) =>
        await PortariasNoBancoDeTeste.CadastrarAsync(c.Contexto, c.ProcessoId, numero, (await c.BancaDaEtapaAsync()).BancaId);

    private static async Task<(PortariaDeDesignacao Portaria, TermoEnviadoNaInclusao Termo)> PortariaComTermoAbertoAsync(
        CenarioDeDesignacaoParaAutorizacao c, string numero)
    {
        PortariaDeDesignacao portaria = await NovaPortariaAsync(c, numero);
        return (portaria, await ApoioDaPortariaConcorrente.TermoAbertoAsync(c.Contexto, portaria));
    }

    private static async Task<(PortariaDeDesignacao Portaria, PessoaDaPortaria Pessoa)> PortariaComPessoaAsync(
        CenarioDeDesignacaoParaAutorizacao c)
    {
        PortariaDeDesignacao portaria = await NovaPortariaAsync(c, "PORTARIA 2/2025");
        PessoaDaPortaria pessoa = await PortariasNoBancoDeTeste.IncluirAsync(c.Contexto, portaria.Id, new("emissor", "conta-a"));
        return (portaria, pessoa);
    }

    private static async Task<Result<PessoaIncluidaDto>> IncluirAsync(
        TransacaoQueRetemBloqueios t, PortariaDeDesignacao portaria, TermoEnviadoNaInclusao? termo)
    {
        PedidoDeInclusaoNaPortaria pedido = new(
            ApoioDaPortariaConcorrente.CpfFicticio, "(94) 99999-0000", "maria@exemplo.test", termo);
        return (await ApoioDaPortariaConcorrente.Inclusao(t, "conta-a")
            .Handle(new(portaria.ProcessoSeletivoId, portaria.Id, pedido), default)).Resposta;
    }

    private static Task<(Result Resposta, IEnumerable<object> Mensagens)> RetirarAsync(
        TransacaoQueRetemBloqueios t, PortariaDeDesignacao portaria, Guid pessoaId) =>
        ApoioDaPortariaConcorrente.Retirada(t).Handle(new(portaria.ProcessoSeletivoId, portaria.Id, pessoaId), default);

    private static Task<bool> ExisteTermoAsync(CenarioDeDesignacaoParaAutorizacao c, Guid? termoId) =>
        c.Contexto.Set<TermoAssinadoDaBanca>().AsNoTracking().AnyAsync(termo => termo.Id == termoId);
}
