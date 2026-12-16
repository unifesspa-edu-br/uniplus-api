namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDaInscricao;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.CenarioDeInscricaoPublicada;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.PublicacaoDoProcessoDeTeste;

/// <summary>
/// O arranjo grava diretamente o envio do formulário facultativo e sua resposta, pois o envio normal
/// só grava formulários obrigatórios; o cenário de leituras também grava um segundo comprovante diretamente.
/// Estes testes não cobrem uma chamada já publicada que cite o formulário.
/// Estes testes não cobrem a retirada conjunta de uma exigência de documento ligada ao formulário.
/// </summary>
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
[Trait("Category", "Integration")]
public sealed class RetiradaDeFormularioFacultativoComEnvioTests(InscricaoDbFixture fixture)
{
    internal const string Formulario = "COMPLEMENTO_FACULTATIVO";
    internal const string Campo = "RESPOSTA_COMPLEMENTAR";
    internal const string Resposta = "Conteúdo gravado";
    private readonly CenarioDeInscricaoPublicada _cenario = new(fixture);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Retificacao_FormularioEnviado_TitularConservaOsDadosDoEnvio(bool envioNaVersaoPosterior)
    {
        (Guid processoId, Guid inscricaoId, Guid versao, DateTimeOffset enviadoEm, _, _) = await PrepararAsync(envioNaVersaoPosterior);
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        Result<InscricaoDto> leitura = await _cenario.ObterAsync(db, processoId, UsuarioComCpf(PersonasDeTeste.FernandaDrumond));
        leitura.IsSuccess.Should().BeTrue(leitura.Error?.Message);
        leitura.Value!.Id.Should().Be(inscricaoId);
        leitura.Value.FormulariosEnviados.Should().ContainSingle(e => e.FormularioCodigo == Formulario)
            .Which.Should().Be(new EnvioDeFormulario(Formulario, "fase_resultado_final", versao, enviadoEm));
        leitura.Value.Formulario.Respostas[Campo].GetString().Should().Be(Resposta);
    }

    [Fact]
    public async Task Retificacao_FormularioEnviado_EncerramentoPreservaEnvio()
    {
        (_, Guid inscricaoId, Guid versao, DateTimeOffset enviadoEm, _, _) = await PrepararAsync();
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        PreenchimentoDoFormularioRecord inscricao = await db.PreenchimentosDoFormulario.SingleAsync(p => p.InscricaoId == inscricaoId && p.FormularioCodigo == FormularioDeTeste.CodigoDaInscricao);
        FakeTimeProvider relogio = new(CenarioDoEncerramentoDoPrazo.Fim.AddDays(1));
        ProcessoSeletivoRepository processos = ProcessoSeletivoRepositoryDeTeste.Criar(db);
        EncerrarPrazoDoPreenchimentoCommandHandler handler = new(new EncerramentoDoPrazoRepository(db),
            RepositoriosDaInscricaoDeTeste.Inscricoes(db, fixture, relogio: relogio), db, relogio, new PrazoDoFormularioResolver(processos, RegistroCodecs));
        await handler.Handle(new EncerrarPrazoDoPreenchimentoCommand(inscricao.Id, CenarioDoEncerramentoDoPrazo.Fim), CancellationToken.None);
        db.ChangeTracker.Clear();
        PreenchimentoDoFormularioRecord complemento = await db.PreenchimentosDoFormulario.SingleAsync(p => p.InscricaoId == inscricaoId && p.FormularioCodigo == Formulario);
        complemento.Situacao.Should().Be(SituacaoDoPreenchimento.Enviado);
        complemento.VersaoConfiguracaoId.Should().Be(versao);
        complemento.EnviadoEm.Should().Be(enviadoEm);
        (await db.PreenchimentosDoFormulario.SingleAsync(p => p.Id == inscricao.Id)).PrazoEncerradoNoFim.Should().Be(CenarioDoEncerramentoDoPrazo.Fim);
    }

    [Fact]
    public async Task Retificacao_NovaInscricao_NaoOfereceFormularioRetirado()
    {
        (Guid processoId, _, Guid versao, DateTimeOffset enviadoEm, _, _) = await PrepararAsync(aposEnvio: ConferirFormularioAntesAsync);
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        Result<InscricaoDto> nova = await _cenario.IniciarRascunhoAsync(db, processoId, UsuarioComCpf(PersonasDeTeste.KevinCarvalho), GeoQueConfirma());
        nova.IsSuccess.Should().BeTrue(nova.Error?.Message);
        (await ProjetarFormularioAtualAsync(db, processoId)).Should().BeNull();
        Result<InscricaoDto> anterior = await _cenario.ObterAsync(db, processoId, UsuarioComCpf(PersonasDeTeste.FernandaDrumond));
        anterior.IsSuccess.Should().BeTrue(anterior.Error?.Message);
        anterior.Value!.FormulariosEnviados.Should().ContainSingle(e => e.FormularioCodigo == Formulario)
            .Which.Should().Be(new EnvioDeFormulario(Formulario, "fase_resultado_final", versao, enviadoEm));
    }

    [Fact]
    public async Task Reinclusao_FormularioEnviado_PreservaUmUnicoEnvio()
    {
        (Guid processoId, Guid inscricaoId, Guid versao, DateTimeOffset enviadoEm, ProcessoSeletivo processo, DadosEdital dados) = await PrepararAsync();
        AdicionarFormulario(processo);
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        PreenchimentoDoFormularioRecord antes = await db.PreenchimentosDoFormulario.AsNoTracking()
            .SingleAsync(p => p.InscricaoId == inscricaoId && p.FormularioCodigo == Formulario);
        antes.Situacao.Should().Be(SituacaoDoPreenchimento.Enviado);
        await PublicarRetificacaoAsync(db, processoId, processo, dados);
        Result<InscricaoDto> leitura = await _cenario.ObterAsync(db, processoId, UsuarioComCpf(PersonasDeTeste.FernandaDrumond));
        leitura.IsSuccess.Should().BeTrue(leitura.Error?.Message);
        leitura.Value!.FormulariosEnviados.Should().ContainSingle(e => e.FormularioCodigo == Formulario)
            .Which.Should().Be(new EnvioDeFormulario(Formulario, "fase_resultado_final", versao, enviadoEm));
        leitura.Value.Formulario.Respostas[Campo].GetString().Should().Be(Resposta);
        await ConferirIdentidadeDoEnvioAsync(db, inscricaoId, antes);
    }

    private async Task ConferirFormularioAntesAsync(UniPlusDbContext db, Guid inscricaoId)
    {
        Inscricao inscricao = (await _cenario.NovoRepositorioDeInscricao(db).ObterPorIdAsync(inscricaoId))!;
        FormularioApresentadoDoProcessoDto? formulario = await ProjetarFormularioAtualAsync(db, inscricao.ProcessoSeletivoId);
        formulario.Should().NotBeNull();
        formulario!.Codigo.Should().Be(Formulario);
    }

    private static async Task ConferirIdentidadeDoEnvioAsync(UniPlusDbContext db, Guid inscricaoId, PreenchimentoDoFormularioRecord antes)
    {
        PreenchimentoDoFormularioRecord depois = await db.PreenchimentosDoFormulario.AsNoTracking()
            .SingleAsync(p => p.InscricaoId == inscricaoId && p.FormularioCodigo == Formulario);
        depois.Id.Should().Be(antes.Id);
        depois.Situacao.Should().Be(SituacaoDoPreenchimento.Enviado);
        depois.EnviadoEm.Should().Be(antes.EnviadoEm);
    }

    internal async Task<(Guid, Guid, Guid, DateTimeOffset, ProcessoSeletivo, DadosEdital)> PrepararAsync(bool envioNaVersaoPosterior = false, Func<UniPlusDbContext, Guid, Task>? aposEnvio = null)
    {
        ProcessoSeletivo processo = ProcessosDeInscricaoDeTeste.NovoProcessoDeInscricao(nameof(RetiradaDeFormularioFacultativoComEnvioTests));
        AdicionarFormulario(processo);
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        (Guid processoId, DadosEdital dados) = await PublicarEDivulgarAsync(db, processo);
        Inscricao inscricao = await EnviarInscricaoAsync(db, processoId, processo);
        if (envioNaVersaoPosterior)
            await PublicarRetificacaoAsync(db, processoId, processo, dados);
        Guid versao = await VersaoAtualAsync(db, processoId);
        PreenchimentoDoFormularioRecord preenchimento = await GravarEnvioHistoricoAsync(db, inscricao.Id, versao);
        if (envioNaVersaoPosterior)
            versao.Should().NotBe(inscricao.Formulario.VersaoFormularioId);
        await (aposEnvio?.Invoke(db, inscricao.Id) ?? Task.CompletedTask);
        ProcessoSeletivo retificado = await PublicarSemFormularioAsync(db, processoId, dados);
        return (processoId, inscricao.Id, preenchimento.VersaoConfiguracaoId, preenchimento.EnviadoEm!.Value, retificado, dados);
    }

    private static async Task<ProcessoSeletivo> PublicarSemFormularioAsync(UniPlusDbContext db, Guid processoId, DadosEdital dados)
    {
        ProcessoSeletivo retificado = ProcessosDeInscricaoDeTeste.NovoProcessoDeInscricao(nameof(RetiradaDeFormularioFacultativoComEnvioTests));
        retificado.FormularioDoCodigo(Formulario).Should().BeNull();
        await PublicarRetificacaoAsync(db, processoId, retificado, dados);
        return retificado;
    }

    private static async Task<FormularioApresentadoDoProcessoDto?> ProjetarFormularioAtualAsync(UniPlusDbContext db, Guid processoId)
    {
        VersaoConfiguracao atual = (await ProcessoSeletivoRepositoryDeTeste.Criar(db).ObterVersoesAsync(processoId, CancellationToken.None))
            .MaxBy(static v => v.NumeroVersao)!;
        Result<FormularioApresentadoDoProcessoDto?> resultado = ProjecaoDoFormularioDaVersao.Projetar(
            atual, FormulariosDoProcessoDeTeste.Codigo(Formulario), RegistroCodecs, acervoDaComprovacao: null);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        return resultado.Value;
    }

    private static async Task<Guid> VersaoAtualAsync(UniPlusDbContext db, Guid processoId) =>
        (await ProcessoSeletivoRepositoryDeTeste.Criar(db).ObterVersoesAsync(processoId, CancellationToken.None))
            .MaxBy(static v => v.NumeroVersao)!.Id;

    private async Task<Inscricao> EnviarInscricaoAsync(UniPlusDbContext db, Guid processoId, ProcessoSeletivo processo)
    {
        string etag = await _cenario.IniciarComoFernandaAsync(db, processoId);
        Result<ReciboDaInscricaoDto> envio = await _cenario.EnviarAsync(db, processoId,
            PedidoDeEnvio(processo, new Dictionary<string, JsonElement>(StringComparer.Ordinal)), etag, "00003708");
        envio.IsSuccess.Should().BeTrue(envio.Error?.Message);
        return (await _cenario.RelerAsync(processoId)).Inscricao;
    }

    private static async Task<PreenchimentoDoFormularioRecord> GravarEnvioHistoricoAsync(UniPlusDbContext db, Guid inscricaoId, Guid versao)
    {
        DateTimeOffset instante = DentroDoPeriodo.GetUtcNow();
        PreenchimentoDoFormularioRecord? preenchimento = await db.PreenchimentosDoFormulario
            .SingleOrDefaultAsync(p => p.InscricaoId == inscricaoId && p.FormularioCodigo == Formulario);
        preenchimento ??= CriarPreenchimento(db, inscricaoId, instante);
        preenchimento.VersaoConfiguracaoId = versao;
        preenchimento.Situacao = SituacaoDoPreenchimento.Enviado;
        preenchimento.EnviadoEm = instante;
        db.RespostasDaInscricao.Add(RespostaGravada(inscricaoId, preenchimento.Id));
        await db.SaveChangesAsync();
        return preenchimento;
    }

    private static RespostaDaInscricaoRecord RespostaGravada(Guid inscricaoId, Guid preenchimentoId) => new()
    {
        Id = Guid.CreateVersion7(),
        InscricaoId = inscricaoId,
        PreenchimentoId = preenchimentoId,
        DadoCodigo = Campo,
        Origem = OrigemDaResposta.Informada,
        Tipo = TipoDoValorDeResposta.Texto,
        ValorTexto = Resposta,
    };

    private static PreenchimentoDoFormularioRecord CriarPreenchimento(UniPlusDbContext db, Guid inscricaoId, DateTimeOffset instante)
    {
        PreenchimentoDoFormularioRecord preenchimento = new()
        {
            Id = Guid.CreateVersion7(),
            InscricaoId = inscricaoId,
            FormularioCodigo = Formulario,
            FaseChave = "fase_resultado_final",
            Motivo = MotivoDoPreenchimento.Formulario,
            CreatedAt = instante,
        };
        db.PreenchimentosDoFormulario.Add(preenchimento);
        return preenchimento;
    }

    private static void AdicionarFormulario(ProcessoSeletivo processo)
    {
        Guid fase = processo.FormularioDe(PapelDoFormularioDeTeste.Inscricao)!.FaseId!.Value;
        processo.DefinirFormularioSemConjuntoBasico(Formulario, fase, obrigatorio: false);
        processo.DefinirDadosColetados(FormulariosDoProcessoDeTeste.Codigo(Formulario),
            [DadoColetadoDeTeste.Coletando(Campo, 0).DeTexto("LIVRE").ComObrigatoriedade(Obrigatoriedade.Sempre).NaSecao(FormularioDeTeste.Secao).Construir()],
            FormularioDeTeste.CatalogoDeTeste).IsSuccess.Should().BeTrue();
    }
}
