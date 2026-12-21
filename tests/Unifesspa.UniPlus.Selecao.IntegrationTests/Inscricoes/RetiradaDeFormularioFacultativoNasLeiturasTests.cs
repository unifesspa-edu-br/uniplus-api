namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Comprovantes;
using Unifesspa.UniPlus.Selecao.Application.Services.InscricaoAdministrativa;
using Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.CenarioDeInscricaoPublicada;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.RetiradaDeFormularioFacultativoComEnvioTests;

/// <summary>
/// O arranjo grava diretamente o envio do formulário facultativo e sua resposta, pois o envio normal
/// só grava formulários obrigatórios; também grava um segundo comprovante para consultar esse histórico.
/// A resposta do formulário facultativo está ausente nas leituras, uma lacuna de regra ainda existente.
/// Estes testes não cobrem uma chamada já publicada que cite o formulário.
/// A retirada conjunta de uma exigência ligada ao formulário é coberta em teste de aplicação.
/// </summary>
[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class RetiradaDeFormularioFacultativoNasLeiturasTests(InscricaoDbFixture fixture)
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Leituras_FormularioFacultativoEnviado_NaoMudamDepoisDaRetirada(bool envioNaVersaoPosterior)
    {
        CenarioDeInscricaoPublicada cenario = new(fixture);
        InscricaoAdministrativaDto? administrativaAntes = null;
        ComprovanteDaInscricaoDto? comprovanteAntes = null;
        (Guid processoId, Guid inscricaoId, Guid versao, DateTimeOffset enviadoEm, _, _) =
            await new RetiradaDeFormularioFacultativoComEnvioTests(fixture).PrepararAsync(envioNaVersaoPosterior, async (db, id) =>
                (administrativaAntes, comprovanteAntes) = await LerAntesAsync(db, cenario, id));

        await using UniPlusDbContext db = cenario.CriarDbContext();
        InscricaoAdministrativaDto administrativaDepois = await LerAdministrativaAsync(db, cenario, processoId, inscricaoId);
        Inscricao inscricaoDepois = (await cenario.NovoRepositorioDeInscricao(db).ObterPorIdAsync(inscricaoId))!;
        ComprovanteDaInscricaoDto comprovanteDepois = await LerComprovanteAsync(db, cenario, inscricaoDepois);

        ConferirAdministrativas(administrativaAntes!, administrativaDepois, versao, enviadoEm);
        ConferirComprovantes(comprovanteAntes!, comprovanteDepois);
    }

    private static async Task<(InscricaoAdministrativaDto, ComprovanteDaInscricaoDto)> LerAntesAsync(UniPlusDbContext db, CenarioDeInscricaoPublicada cenario, Guid id)
    {
        await GravarComprovanteHistoricoAsync(db, cenario, id);
        Inscricao inscricao = (await cenario.NovoRepositorioDeInscricao(db).ObterPorIdAsync(id))!;
        return (await LerAdministrativaAsync(db, cenario, inscricao.ProcessoSeletivoId, id), await LerComprovanteAsync(db, cenario, inscricao));
    }

    private static void ConferirAdministrativas(InscricaoAdministrativaDto antes, InscricaoAdministrativaDto depois, Guid versao, DateTimeOffset enviadoEm)
    {
        antes.Should().NotBeNull();
        foreach (InscricaoAdministrativaDto administrativa in new[] { antes, depois })
        {
            administrativa.FormulariosEnviados.Should().NotBeNull();
            administrativa.FormulariosEnviados!.Should().ContainSingle(e => e.FormularioCodigo == Formulario)
                .Which.Should().Be(new EnvioDeFormulario(Formulario, "fase_resultado_final", versao, enviadoEm));
            administrativa.Secoes.SelectMany(static s => s.Itens).Should().ContainSingle(i => i.DadoCodigo == "DESEJA_NOME_SOCIAL")
                .Which.Valor!.Value.GetBoolean().Should().BeFalse();
            administrativa.Secoes.SelectMany(static s => s.Itens).Should().NotContain(i => i.DadoCodigo == Campo);
            administrativa.Secoes.SelectMany(static s => s.Grupos).SelectMany(static g => g.Ocorrencias)
                .SelectMany(static o => o.Itens).Should().NotContain(i => i.DadoCodigo == Campo);
        }

        JsonSerializer.Serialize(depois).Should().Be(JsonSerializer.Serialize(antes));
    }

    private static void ConferirComprovantes(ComprovanteDaInscricaoDto antes, ComprovanteDaInscricaoDto depois)
    {
        antes.Should().NotBeNull();
        foreach (ComprovanteDaInscricaoDto comprovante in new[] { antes, depois })
        {
            comprovante.Formulario.Secoes.SelectMany(static s => s.Itens).Should().ContainSingle(i => i.Rotulo == "RG")
                .Which.Valor!.Value.GetString().Should().Be("1234567");
            string secoes = SecoesDoComprovante(comprovante);
            secoes.Should().NotContain(Campo).And.NotContain(Resposta).And.NotContain(Formulario);
        }

        JsonSerializer.Serialize(depois).Should().Be(JsonSerializer.Serialize(antes));
    }

    private static string SecoesDoComprovante(ComprovanteDaInscricaoDto dto) => JsonSerializer.Serialize(dto.Formulario.Secoes.Select(static s => new
    {
        s.Codigo,
        s.Titulo,
        s.Itens,
        Grupos = s.Grupos.Select(static g => new { g.Codigo, g.Rotulo, Ocorrencias = g.Ocorrencias.Select(static o => new { o.Titulo, o.Itens }) }),
    }));

    private static async Task<InscricaoAdministrativaDto> LerAdministrativaAsync(UniPlusDbContext db, CenarioDeInscricaoPublicada cenario, Guid processoId, Guid inscricaoId)
    {
        ProcessoSeletivoRepository processos = ProcessoSeletivoRepositoryDeTeste.Criar(db);
        InscricaoRepository inscricoes = cenario.NovoRepositorioDeInscricao(db);
        LeituraDaInscricaoAdministrativa leitura = new(processos, inscricoes, RegistroCodecs,
            new LeituraDosRegistrosDaInscricao(cenario.NovoRepositorioDeComprovantes(db), new DocumentoDaInscricaoRepository(db)), inscricoes);
        Inscricao inscricao = (await inscricoes.ObterPorIdAsync(inscricaoId))!;
        VersaoConfiguracao fixada = (await processos.ObterVersoesAsync(processoId, CancellationToken.None))
            .Single(v => v.Id == inscricao.Formulario.VersaoFormularioId);
        EnvelopeReidratado envelope = ContextoDaVersaoFixadaResolver.Reidratar(fixada, RegistroCodecs).Value!;
        ConteudoDaInscricao? conteudo = await leitura.LerAsync(inscricaoId, envelope, [], CancellationToken.None);
        conteudo.Should().NotBeNull();
        return MontarAdministrativa(processoId, conteudo!);
    }

    private static InscricaoAdministrativaDto MontarAdministrativa(Guid processoId, ConteudoDaInscricao conteudo)
    {
        PermissionRequirement requisito = PermissionRequirement.From("selecao:dados-pessoais:consultar", ClassificacaoDeProtecao.Pessoal).Value!;
        DecisoesDaProjecao decisoes = new(new Dictionary<(NaturezaDoItem, ClassificacaoDeProtecao), DecisaoPermitida>
        {
            [(NaturezaDoItem.Dado, ClassificacaoDeProtecao.Pessoal)] = new(requisito, null!, null!),
        });
        return MontadorDaInscricaoAdministrativa.Montar(new ProcessoDaInscricaoDto(processoId, "Processo"), conteudo, new ProjecaoDaInscricao(decisoes, false), false, DadosDaVersao.De(conteudo.Envelope));
    }

    private static async Task<ComprovanteDaInscricaoDto> LerComprovanteAsync(UniPlusDbContext db, CenarioDeInscricaoPublicada cenario, Inscricao inscricao)
    {
        ProcessoSeletivoRepository processos = ProcessoSeletivoRepositoryDeTeste.Criar(db);
        MontadorDoComprovante montador = new(processos, RegistroCodecs,
            new PrazoDaCorrecaoDaInscricao(processos, RegistroCodecs, Fuso(), DentroDoPeriodo), new CancelamentoDoComprovante(Fuso()));
        ComprovanteNaPosicao comprovante = (await cenario.NovoRepositorioDeComprovantes(db).ObterComprovanteAsync(inscricao.Id, 2))!;
        comprovante.Comprovante.IntegridadeConfere().Should().BeTrue();
        Result<ComprovanteDaInscricaoDto> resultado = await montador.MontarAsync(inscricao, comprovante, VisaoDoComprovante.Titular, CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        return resultado.Value!;
    }

    private static async Task GravarComprovanteHistoricoAsync(UniPlusDbContext db, CenarioDeInscricaoPublicada cenario, Guid inscricaoId)
    {
        Inscricao inscricao = (await cenario.NovoRepositorioDeInscricao(db).ObterPorIdAsync(inscricaoId))!;
        ComprovanteDaInscricaoRepository repositorio = cenario.NovoRepositorioDeComprovantes(db);
        ComprovanteInscricao primeiro = (await repositorio.ObterComprovanteAsync(inscricao.Id, 1))!.Comprovante;
        ComprovanteInscricao historico = ComprovanteInscricao.Emitir(inscricao.Id, primeiro.NumeroInscricao, primeiro.Instante.AddSeconds(1),
            inscricao.Formulario.Preenchimento, primeiro.Derivados, primeiro.Documentos,
            ModalidadesDoEnvio.DoComprovante(primeiro.Modalidades, primeiro.ModalidadesSegundaOpcao));
        await repositorio.AdicionarComprovanteAsync(historico);
        await db.SaveChangesAsync();
    }
}
