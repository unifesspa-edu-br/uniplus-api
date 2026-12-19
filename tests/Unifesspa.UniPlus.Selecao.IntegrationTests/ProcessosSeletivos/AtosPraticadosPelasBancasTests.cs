namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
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
        await RegistrarDecisaoAsync(cenario);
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

    private static async Task RegistrarDecisaoAsync(CenarioDeDesignacaoParaAutorizacao cenario)
    {
        InscricaoRecord inscricao = ApoioDaUnidadeDaFaseNaVersaoVigente.InscricaoSubmetida(cenario.ProcessoId, CenarioDeDesignacaoParaAutorizacao.Inicio);
        MotivoDeDecisao motivo = MotivoDeDecisao.Criar(new CamposDoMotivo(TipoMotivoDeDecisao.HomologacaoDasInscricoes.Codigo(),
            $"M{Guid.NewGuid():N}".ToUpperInvariant(), "Motivo fictício", null, SentidoDoMotivo.Desfavoravel)).Value!;
        cenario.Contexto.AddRange(inscricao, motivo);
        DecisaoDaHomologacaoDaInscricao decisao = DecisaoDaHomologacaoDaInscricao.Registrar(
            OcorrenciaDaHomologacao.Criar(cenario.ProcessoId, "item", 1), inscricao.Id, cenario.VersaoId, cenario.Banca.BancaId,
            new(ResultadoDaDecisaoDaHomologacao.Deferida, motivo.Id, null), new("conta-ficticia", null, CenarioDeDesignacaoParaAutorizacao.Inicio), null).Value!;
        cenario.Contexto.Add(decisao);
        await cenario.Contexto.SaveChangesAsync();
    }
}
