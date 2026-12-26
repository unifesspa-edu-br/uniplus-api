namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using NSubstitute;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.CenarioDaInscricaoGravada;

[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class SincronizacaoDasLinhasDaConvocacaoTests(InscricaoDbFixture fixture)
{
    private const string Grupo = "FAMILIA_NA_HABILITACAO";
    private const string Dado = "RENDA_DO_MEMBRO";
    private const string DadoDoEndereco = "ENDERECO_DO_MEMBRO";

    private readonly CenarioDaInscricaoGravada _cenario = new(fixture);

    [Fact(DisplayName = "A pessoa, a resposta e o endereço guardados por outra convocação são atualizados no lugar")]
    public async Task Sincronizar_GuardadoEmOutraConvocacao_AtualizaAsLinhasNoLugar()
    {
        Guid inscricao = await GravarInscricaoAsync(Guid.CreateVersion7());
        PreenchimentoDoFormularioRecord primeira = Preenchimento(inscricao);
        PreenchimentoDoFormularioRecord segunda = Preenchimento(inscricao);
        LinhasDaInscricao guardadas = Membro(primeira, "antes");
        await GravarAsync(guardadas, primeira, segunda);

        await SincronizarAsync(inscricao, Membro(segunda, "depois"));

        ConferirAtualizadasNoLugar(await LerAsync(inscricao), guardadas, segunda.Id);
    }

    private static void ConferirAtualizadasNoLugar(LinhasDaInscricao lidas, LinhasDaInscricao guardadas, Guid preenchimentoId)
    {
        Guid pessoaId = guardadas.Ocorrencias[0].Id;
        lidas.Ocorrencias.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new { Id = pessoaId, PreenchimentoId = preenchimentoId, MembroId = "pessoa-1" });
        lidas.Respostas.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new { guardadas.Respostas[0].Id, PreenchimentoId = preenchimentoId, OcorrenciaId = (Guid?)pessoaId, ValorTexto = "depois" });
        lidas.Enderecos.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new { guardadas.Enderecos[0].Id, PreenchimentoId = preenchimentoId, OcorrenciaId = (Guid?)pessoaId, Logradouro = "depois" });
    }

    [Fact(DisplayName = "A resposta e o endereço de um recurso não se confundem com os de fora dele")]
    public async Task Sincronizar_MesmoDadoEmRecursoDiferente_MantemAsDuasLinhas()
    {
        (PreenchimentoDoFormularioRecord semRecurso, PreenchimentoDoFormularioRecord doRecurso) = await PreenchimentosForaEDentroDeRecursoAsync();
        LinhasDaInscricao guardadas = NoNivelSuperior("antes", semRecurso, doRecurso);
        await GravarAsync(guardadas, semRecurso, doRecurso);

        await SincronizarAsync(semRecurso.InscricaoId, NoNivelSuperior("depois", semRecurso, doRecurso));

        ConferirCadaUmaNoSeuRecurso(await LerAsync(semRecurso.InscricaoId), guardadas);
    }

    private static void ConferirCadaUmaNoSeuRecurso(LinhasDaInscricao lidas, LinhasDaInscricao guardadas)
    {
        lidas.Respostas.Select(static r => (r.Id, r.RecursoId, r.ValorTexto)).Should().BeEquivalentTo(
            guardadas.Respostas.Select(static r => (r.Id, r.RecursoId, "depois")));
        lidas.Enderecos.Select(static e => (e.Id, e.RecursoId, e.Logradouro)).Should().BeEquivalentTo(
            guardadas.Enderecos.Select(static e => (e.Id, e.RecursoId, "depois")));
    }

    private async Task<(PreenchimentoDoFormularioRecord SemRecurso, PreenchimentoDoFormularioRecord DoRecurso)> PreenchimentosForaEDentroDeRecursoAsync()
    {
        Guid processo = await _cenario.PublicarProcessoAsync();
        Guid inscricao = await GravarInscricaoAsync(processo);
        PreenchimentoDoFormularioRecord doRecurso = Preenchimento(inscricao);
        doRecurso.RecursoId = Guid.CreateVersion7();
        doRecurso.PrazoDeRecursoId = await _cenario.AcrescentarPrazoDeRecursoAsync(processo);
        return (Preenchimento(inscricao), doRecurso);
    }

    private async Task<Guid> GravarInscricaoAsync(Guid processo)
    {
        Inscricao inscricao = NovaInscricao(PersonasDeTeste.FernandaDrumond, processo);
        await _cenario.GravarAsync(inscricao);
        return inscricao.Id;
    }

    private async Task GravarAsync(LinhasDaInscricao linhas, params PreenchimentoDoFormularioRecord[] preenchimentos)
    {
        await using UniPlusDbContext contexto = _cenario.CriarDbContext();
        contexto.PreenchimentosDoFormulario.AddRange(preenchimentos);
        contexto.OcorrenciasDeGrupoDaInscricao.AddRange(linhas.Ocorrencias);
        contexto.RespostasDaInscricao.AddRange(linhas.Respostas);
        contexto.EnderecosDaInscricao.AddRange(linhas.Enderecos);
        await contexto.SaveChangesAsync();
    }

    private async Task SincronizarAsync(Guid inscricaoId, LinhasDaInscricao desejadas)
    {
        await using UniPlusDbContext contexto = _cenario.CriarDbContext();
        List<PreenchimentoDoFormularioRecord> daConvocacao = await contexto.PreenchimentosDoFormulario.AsNoTracking()
            .Where(p => p.InscricaoId == inscricaoId && p.ConvocacaoId != null).ToListAsync();
        LinhasDaInscricao atuais = await LinhasDaInscricao.CarregarParaGravarAsync(contexto, inscricaoId, daConvocacao, CancellationToken.None);
        new SincronizacaoDasLinhasDaInscricao(contexto, Substitute.For<IArquivosAApagarRepository>()).Sincronizar(atuais, desejadas);
        await contexto.SaveChangesAsync();
    }

    /// <summary>As linhas dos formulários de convocação, sem as que a própria inscrição gravou.</summary>
    private async Task<LinhasDaInscricao> LerAsync(Guid inscricaoId)
    {
        await using UniPlusDbContext contexto = _cenario.CriarDbContext();
        List<PreenchimentoDoFormularioRecord> daConvocacao = await contexto.PreenchimentosDoFormulario.AsNoTracking()
            .Where(p => p.InscricaoId == inscricaoId && p.ConvocacaoId != null).ToListAsync();
        return await LinhasDaInscricao.CarregarParaGravarAsync(contexto, inscricaoId, daConvocacao, CancellationToken.None);
    }

    private static PreenchimentoDoFormularioRecord Preenchimento(Guid inscricaoId) => new()
    {
        Id = Guid.CreateVersion7(),
        InscricaoId = inscricaoId,
        FormularioCodigo = "HABILITACAO",
        FaseChave = "fase_habilitacao",
        VersaoConfiguracaoId = Guid.CreateVersion7(),
        Motivo = MotivoDoPreenchimento.Formulario,
        ConvocacaoId = Guid.CreateVersion7(),
        ModalidadeCodigo = "LB_EP",
        ModalidadeNome = "Modalidade LB_EP",
        Situacao = SituacaoDoPreenchimento.Rascunho,
        CreatedAt = new DateTimeOffset(2026, 2, 5, 12, 0, 0, TimeSpan.Zero),
    };

    private static LinhasDaInscricao Membro(PreenchimentoDoFormularioRecord preenchimento, string valor)
    {
        OcorrenciaDeGrupoDaInscricaoRecord pessoa = new()
        {
            Id = Guid.CreateVersion7(),
            InscricaoId = preenchimento.InscricaoId,
            PreenchimentoId = preenchimento.Id,
            GrupoCodigo = Grupo,
            MembroId = "pessoa-1",
        };
        return new([Resposta(preenchimento, valor, pessoa.Id)], [Endereco(preenchimento, valor, pessoa.Id)], [pessoa], [], []);
    }

    private static LinhasDaInscricao NoNivelSuperior(string valor, params PreenchimentoDoFormularioRecord[] preenchimentos) => new(
        [.. preenchimentos.Select(p => Resposta(p, valor, ocorrenciaId: null))],
        [.. preenchimentos.Select(p => Endereco(p, valor, ocorrenciaId: null))],
        [], [], []);

    private static RespostaDaInscricaoRecord Resposta(PreenchimentoDoFormularioRecord preenchimento, string valor, Guid? ocorrenciaId) => new()
    {
        Id = Guid.CreateVersion7(),
        InscricaoId = preenchimento.InscricaoId,
        PreenchimentoId = preenchimento.Id,
        RecursoId = preenchimento.RecursoId,
        OcorrenciaId = ocorrenciaId,
        DadoCodigo = Dado,
        Origem = OrigemDaResposta.Informada,
        Tipo = TipoDoValorDeResposta.Texto,
        ValorTexto = valor,
    };

    private static EnderecoDaInscricaoRecord Endereco(PreenchimentoDoFormularioRecord preenchimento, string logradouro, Guid? ocorrenciaId) => new()
    {
        Id = Guid.CreateVersion7(),
        InscricaoId = preenchimento.InscricaoId,
        PreenchimentoId = preenchimento.Id,
        RecursoId = preenchimento.RecursoId,
        OcorrenciaId = ocorrenciaId,
        DadoCodigo = DadoDoEndereco,
        Origem = OrigemDaResposta.Informada,
        Logradouro = logradouro,
    };
}
