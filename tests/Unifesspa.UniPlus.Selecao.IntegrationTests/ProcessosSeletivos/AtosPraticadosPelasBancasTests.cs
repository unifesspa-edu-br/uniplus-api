namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Services.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class AtosPraticadosPelasBancasTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact]
    public async Task LerAsync_PublicacaoDaBanca_ContaSomenteParaBancaEProcessoPedidos()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        await using CenarioDeDesignacaoParaAutorizacao outro = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        await PublicarAsync(cenario);
        AtosPraticadosPelasBancas leitor = new(cenario.Contexto);
        (await leitor.LerAsync(cenario.ProcessoId, [cenario.Banca.BancaId], default)).ComPublicacao.Should().ContainSingle().Which.Should().Be(cenario.Banca.BancaId);
        (await leitor.LerAsync(cenario.ProcessoId, [outro.Banca.BancaId], default)).ComPublicacao.Should().BeEmpty();
        (await leitor.LerAsync(outro.ProcessoId, [cenario.Banca.BancaId], default)).ComPublicacao.Should().BeEmpty();
    }

    private static async Task PublicarAsync(CenarioDeDesignacaoParaAutorizacao cenario)
    {
        DocumentoAPublicar documento = DocumentoAPublicar.IniciarPendente(cenario.ProcessoId, FinalidadeDoDocumento.DocumentoDeAto,
            "resultado.pdf", TiposDeMidiaDeArquivo.Pdf, TimeProvider.System, TimeSpan.FromMinutes(15)).Value!;
        new DocumentoAPublicarConfirmadoDeTeste(documento).Confirmar(1024, new string('a', 64), TimeProvider.System).IsSuccess.Should().BeTrue();
        cenario.Contexto.DocumentosAPublicar.Add(documento);
        IdentidadeDoItemDoEdital item = IdentidadeDoItemDoEdital.DaFase(Guid.NewGuid(), "RESULTADO", PapelDaPublicacaoPrevista.Definitivo);
        ContextoDaPublicacao contexto = new(Guid.NewGuid(), cenario.VersaoId, cenario.Banca.BancaId);
        AtoDoProcesso ato = AtoDoProcesso.Registrar(new NovoAtoDoProcesso(Guid.CreateVersion7(), cenario.ProcessoId, item.AtoCodigo,
            "Resultado", null, new DateOnly(2025, 12, 1), "Diretoria", "ceps", IdentificadoresDeTeste.NovoValor(), documento.Id, [],
            PublicacaoDoItemDoEdital.Original(item, PublicacaoDoItemDoEdital.PrimeiroCiclo, contexto: contexto)), TimeProvider.System.GetUtcNow()).Value!;
        await new AtoDoProcessoRepository(cenario.Contexto).AdicionarAsync(ato);
        await cenario.Contexto.SaveChangesAsync();
    }

    [Fact]
    public async Task LerAsync_EnvioAntigoSemBanca_IdentificaApenasEtapa()
    {
        CenarioDeFasesDoProcessoPublicado cenario = new(fixture);
        (Guid processo, _, EtapaProcesso etapa) = await cenario.PublicadoAsync("PS envio antigo");
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        Guid id = Guid.NewGuid();
        string hash = new('d', 64);
        // dado gravado antes de a coluna da banca existir
        await contexto.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO selecao.geracoes_de_envio_ao_inep
                (id, processo_seletivo_id, etapa_processo_id, edicao_codigo, leiaute_codigo, leiaute_versao, leiaute_hash, gerado_por, gerado_em, total_de_cpfs)
            VALUES ({id}, {processo}, {etapa.Id}, '2026', 'INEP_ENEM_ENVIO', 'v1', {hash}, 'conta-ficticia', {DateTimeOffset.UtcNow}, 0)
            """);
        AtosDasBancas resultado = await new AtosPraticadosPelasBancas(contexto).LerAsync(processo, [Guid.NewGuid()], default);
        resultado.ComEnvioAoInepGravado.Should().BeEmpty();
        resultado.EtapasComEnvioOuNotaDoInep.Should().ContainSingle().Which.Should().Be(etapa.Id);
    }

    [Fact(DisplayName = "Banca sem atos devolve todas as listas vazias")]
    public async Task LerAsync_BancaSemNenhumAto_DevolveTudoVazio()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        AtosDasBancas resultado = await new AtosPraticadosPelasBancas(cenario.Contexto).LerAsync(cenario.ProcessoId, [cenario.Banca.BancaId], default);
        resultado.ComDecisaoDaHomologacao.Should().BeEmpty();
        resultado.ComPublicacao.Should().BeEmpty();
        resultado.ComEnvioAoInepGravado.Should().BeEmpty();
        resultado.EtapasComEnvioOuNotaDoInep.Should().BeEmpty();
        resultado.ComRecursoEncaminhado.Should().BeEmpty();
    }

    [Fact(DisplayName = "O recurso encaminhado conta para a banca atual e para a anterior, mesmo decidido, e só no processo e nas bancas pedidas")]
    public async Task LerAsync_RecursoEncaminhado_ContaTodasAsBancasQueOReceberam()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        await using CenarioDeDesignacaoParaAutorizacao outro = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        (Guid anterior, Guid atual) = (cenario.Banca.BancaId, (await cenario.BancaDaEtapaAsync()).BancaId);
        await RecursoEncaminhadoNoBanco.DecidirAsync(cenario.Contexto, await RecursoEncaminhadoNoBanco.GravarAsync(cenario, anterior, atual));
        AtosPraticadosPelasBancas leitor = new(cenario.Contexto);

        (await leitor.LerAsync(cenario.ProcessoId, [anterior, atual, outro.Banca.BancaId], default)).ComRecursoEncaminhado.Should().BeEquivalentTo([anterior, atual]);
        (await leitor.LerAsync(cenario.ProcessoId, [atual], default)).ComRecursoEncaminhado.Should().Equal(atual);
        (await leitor.LerAsync(outro.ProcessoId, [anterior, atual], default)).ComRecursoEncaminhado.Should().BeEmpty();
    }

    [Fact(DisplayName = "A banca com a designação revogada sai na retificação, e deixa de sair quando recebeu recurso para julgar")]
    public async Task Conferir_DesignacaoRevogada_SoSaiSemRecursoEncaminhado()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        DateTimeOffset revogacao = CenarioDeDesignacaoParaAutorizacao.Inicio.AddDays(1);
        cenario.Presidencia.Revogar(CenarioDeDesignacaoParaAutorizacao.Presidente, revogacao).IsSuccess.Should().BeTrue();
        cenario.VicePresidencia.Revogar(CenarioDeDesignacaoParaAutorizacao.Presidente, revogacao).IsSuccess.Should().BeTrue();
        await cenario.Contexto.SaveChangesAsync();
        (await RecusasDaRetiradaAsync(cenario, revogacao.AddDays(1))).Should().BeEmpty();

        await RecursoEncaminhadoNoBanco.GravarAsync(cenario, cenario.Banca.BancaId);

        FieldError recusa = (await RecusasDaRetiradaAsync(cenario, revogacao.AddDays(1))).Should().ContainSingle().Subject;
        recusa.Error.Code.Should().Be(RetificacaoErrorCodes.BancaComAtoPraticadoNaoSai);
        recusa.Error.Message.Should().Contain("recebimento de recurso para julgar");
    }

    private static async Task<IReadOnlyList<FieldError>> RecusasDaRetiradaAsync(CenarioDeDesignacaoParaAutorizacao cenario, DateTimeOffset instante)
    {
        Guid banca = cenario.Banca.BancaId;
        IReadOnlyDictionary<Guid, ResumoDaComposicaoDaBanca> composicoes =
            await new ConsultaDaComposicaoDasBancas(cenario.Contexto).ResumirAsync([banca], instante, CancellationToken.None);
        HashSet<Guid> registradas = [.. composicoes.Where(static item => item.Value.TemDesignacaoRegistradaVigenteOuFutura).Select(static item => item.Key)];
        HashSet<Guid> emMontagem = [.. composicoes.Where(static item => item.Value.TemRascunho).Select(static item => item.Key)];
        AtosDasBancas atos = await new AtosPraticadosPelasBancas(cenario.Contexto).LerAsync(cenario.ProcessoId, [banca], default);
        BancaRetirada retirada = new(LugarDaBanca.Fase, "fase", ChaveLocal.Criar("homologacao").Value!, banca, "/cronograma/fases/0/bancasRequeridas");
        return ConferenciaDosVinculosDasBancasRetiradas.Conferir([retirada], registradas, emMontagem, atos);
    }

    [Fact]
    public async Task LerAsync_SemBancas_DevolveNenhum()
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        AtosDasBancas resultado = await new AtosPraticadosPelasBancas(contexto).LerAsync(Guid.NewGuid(), [], default);
        resultado.ComDecisaoDaHomologacao.Should().BeEmpty();
        resultado.ComPublicacao.Should().BeEmpty();
        resultado.ComEnvioAoInepGravado.Should().BeEmpty();
        resultado.EtapasComEnvioOuNotaDoInep.Should().BeEmpty();
    }

    [Fact]
    public async Task LerAsync_DecisaoEmOutroProcessoOuBancaNaoPedida_NaoConta()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        await using CenarioDeDesignacaoParaAutorizacao outro = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        await ApoioDaDecisaoDaHomologacao.RegistrarAsync(cenario.Contexto, cenario.ProcessoId, cenario.VersaoId, cenario.Banca.BancaId, CenarioDeDesignacaoParaAutorizacao.Inicio);
        AtosPraticadosPelasBancas leitor = new(cenario.Contexto);
        (await leitor.LerAsync(cenario.ProcessoId, [cenario.Banca.BancaId], default)).ComDecisaoDaHomologacao.Should().ContainSingle().Which.Should().Be(cenario.Banca.BancaId);
        (await leitor.LerAsync(cenario.ProcessoId, [outro.Banca.BancaId], default)).ComDecisaoDaHomologacao.Should().BeEmpty();
        (await leitor.LerAsync(outro.ProcessoId, [cenario.Banca.BancaId], default)).ComDecisaoDaHomologacao.Should().BeEmpty();
    }

    [Fact]
    public async Task LerAsync_EnvioGravado_IdentificaBancaEEtapa()
    {
        CenarioDeFasesDoProcessoPublicado cenario = new(fixture);
        (Guid processo, _, EtapaProcesso etapa) = await cenario.PublicadoAsync("PS envio de teste");
        await new ApoioDaUnidadeDaFaseNaVersaoVigente(fixture).SemearEnvioAoInepAsync(processo, etapa.Id);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        Guid banca = await contexto.GeracoesDeEnvioAoInep.Where(g => g.ProcessoSeletivoId == processo).Select(g => g.Origem!.BancaId).SingleAsync();
        AtosDasBancas resultado = await new AtosPraticadosPelasBancas(contexto).LerAsync(processo, [banca, Guid.NewGuid()], default);
        resultado.ComEnvioAoInepGravado.Should().ContainSingle().Which.Should().Be(banca);
        resultado.EtapasComEnvioOuNotaDoInep.Should().ContainSingle().Which.Should().Be(etapa.Id);
        resultado.ComDecisaoDaHomologacao.Should().BeEmpty();
        resultado.ComPublicacao.Should().BeEmpty();
    }

    [Fact]
    public async Task LerAsync_NotasImportadas_IdentificaEtapaSemBanca()
    {
        CenarioDeFasesDoProcessoPublicado cenario = new(fixture);
        (Guid processo, _, EtapaProcesso etapa) = await cenario.PublicadoAsync("PS notas de teste");
        await new ApoioDaUnidadeDaFaseNaVersaoVigente(fixture).SemearImportacaoDeNotasAsync(processo, etapa.Id, DateTimeOffset.UtcNow);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        AtosDasBancas resultado = await new AtosPraticadosPelasBancas(contexto).LerAsync(processo, [Guid.NewGuid()], default);
        resultado.EtapasComEnvioOuNotaDoInep.Should().ContainSingle().Which.Should().Be(etapa.Id);
        resultado.ComDecisaoDaHomologacao.Should().BeEmpty();
        resultado.ComPublicacao.Should().BeEmpty();
        resultado.ComEnvioAoInepGravado.Should().BeEmpty();
    }
}
