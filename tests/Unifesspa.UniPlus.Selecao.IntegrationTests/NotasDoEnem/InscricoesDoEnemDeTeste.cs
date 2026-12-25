namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Text;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Semeia, direto nas tabelas, o que as notas do ENEM leem de uma inscrição: a resposta do CPF cifrada, o
/// índice cego, a situação e a resposta da edição escolhida. Evita montar o fluxo inteiro da
/// inscrição para provar um cruzamento.
/// </summary>
internal static class InscricoesDoEnemDeTeste
{
    private static readonly DateTimeOffset InstantePadrao = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    public static async Task<ProcessoSeletivo> NovoProcessoAsync(UniPlusDbContext context)
    {
        ProcessoSeletivo processo = ProcessoSeletivo.Criar(
            "PS 2027 — notas do ENEM", TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.InscricaoPropria, Guid.NewGuid(),
            UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!,
            LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, IdentificadoresDeTeste.Novo());
        processo.DefinirCronogramaFases([CenarioIdentidadeDasBancas.Fase(CenarioIdentidadeDasBancas.BancaFase())], [], new([])).IsSuccess.Should().BeTrue();
        context.ProcessosSeletivos.Add(processo);
        await context.SaveChangesAsync();
        return processo;
    }

    /// <summary>
    /// Grava uma versão divulgada mínima do processo, só o que a chave estrangeira do lote exige: o
    /// conteúdo congelado não é lido por quem a usa.
    /// </summary>
    public static async Task<Guid> NovaVersaoAsync(InscricaoDbFixture fixture, Guid processoId)
    {
        await using UniPlusDbContext context = fixture.CreateDbContext();
        VersaoConfiguracao versao = VersaoConfiguracao.Abrir(
            processoId, new DocumentoCongelado(Encoding.UTF8.GetBytes("{}"), "1", "sha256@v1", new string('a', 64)),
            Guid.CreateVersion7(), "integration-test-user", InstantePadrao);
        context.VersoesConfiguracao.Add(versao);
        await context.SaveChangesAsync();
        return versao.Id;
    }

    public static async Task<Guid> NovaInscricaoAsync(InscricaoDbFixture fixture, DadosDaInscricaoDoEnem dados)
    {
        await using UniPlusDbContext context = fixture.CreateDbContext();
        return await NovaInscricaoAsync(context, fixture.Encryption, fixture.BlindIndex, dados);
    }

    public static async Task<Guid> NovaInscricaoAsync(
        UniPlusDbContext context, IUniPlusEncryptionService encryption,
        IUniPlusBlindIndexService blindIndex, DadosDaInscricaoDoEnem dados)
    {
        Guid id = await AcrescentarInscricaoAsync(context, encryption, blindIndex, dados);
        await context.SaveChangesAsync();
        return id;
    }

    /// <summary>Acrescenta ao contexto, sem salvar: quem semeia muitas inscrições salva um grupo de cada vez.</summary>
    public static async Task<Guid> AcrescentarInscricaoAsync(
        UniPlusDbContext context, IUniPlusEncryptionService encryption,
        IUniPlusBlindIndexService blindIndex, DadosDaInscricaoDoEnem dados)
    {
        byte[] cifrado = await encryption.EncryptAsync(
            SelecaoEncryptionKeys.IdentificadoresAesGcm, JsonSerializer.SerializeToUtf8Bytes(dados.Pessoa.Cpf));
        byte[] indice = await new CalculadorDoIndiceCegoDoCpf(blindIndex).ComputarAsync(dados.Pessoa.Cpf);
        Guid id = Guid.CreateVersion7();
        InscricaoRecord inscricao = Inscricao(id, indice, dados);
        context.Inscricoes.Add(inscricao);
        AdicionarRespostas(context, inscricao, cifrado, dados);
        return id;
    }

    private static void AdicionarRespostas(UniPlusDbContext context, InscricaoRecord inscricao, byte[] cifrado, DadosDaInscricaoDoEnem dados)
    {
        Guid preenchimentoId = Guid.CreateVersion7();
        context.PreenchimentosDoFormulario.Add(Preenchimento(preenchimentoId, inscricao));
        RespostaDaInscricaoRecord cpf = RespostaDoCpf(inscricao.Id, cifrado);
        cpf.PreenchimentoId = preenchimentoId;
        context.RespostasDaInscricao.Add(cpf);
        AdicionarRespostasOpcionais(context, inscricao.Id, preenchimentoId, dados);
        if (dados.Nascimento is { } nascimento) context.RespostasDaInscricao.Add(ApoioDoCalculoPelaRota.Nascimento(inscricao.Id, preenchimentoId, nascimento));
    }

    private static PreenchimentoDoFormularioRecord Preenchimento(Guid id, InscricaoRecord inscricao) => new()
    {
        Id = id,
        InscricaoId = inscricao.Id,
        FormularioCodigo = "INSCRICAO",
        FaseChave = "INSCRICAO",
        VersaoConfiguracaoId = inscricao.VersaoFormularioId,
        Motivo = MotivoDoPreenchimento.Formulario,
        Situacao = SituacaoDoPreenchimento.Rascunho,
        CreatedAt = InstantePadrao,
    };

    private static InscricaoRecord Inscricao(Guid id, byte[] indice, DadosDaInscricaoDoEnem dados) => new()
    {
        Id = id,
        ProcessoSeletivoId = dados.ProcessoId,
        CpfIndice = indice,
        ContaId = $"conta-{id:N}",
        EmissorToken = "https://issuer",
        Situacao = dados.Situacao,
        VersaoFormularioId = dados.VersaoFormularioId ?? Guid.CreateVersion7(),
        NumeroInscricao = dados.NumeroDeInscricao ?? $"UNI-{id.ToString("N")[^8..]}",
        Revisao = 1,
        OfertaCursoId = dados.OfertaCursoId,
        OfertaCursoSegundaOpcaoId = dados.OfertaCursoSegundaOpcaoId,
        OfertaCursoListaDeEsperaId = dados.OfertaCursoListaDeEsperaId,
        CreatedAt = InstantePadrao,
    };

    private static RespostaDaInscricaoRecord RespostaDoCpf(Guid inscricaoId, byte[] cifrado) => new()
    {
        Id = Guid.CreateVersion7(),
        InscricaoId = inscricaoId,
        DadoCodigo = ConjuntoBasicoDaInscricao.Cpf,
        Origem = OrigemDaResposta.Informada,
        Tipo = TipoDoValorDeResposta.Texto,
        ValorCifrado = cifrado,
    };

    private static void AdicionarRespostasOpcionais(UniPlusDbContext context, Guid inscricaoId, Guid preenchimentoId, DadosDaInscricaoDoEnem dados)
    {
        AdicionarEdicoes(context, inscricaoId, preenchimentoId, dados);
        if (dados.Nome is not null)
        {
            RespostaDaInscricaoRecord nome = RespostaDoNome(inscricaoId, dados.Nome);
            nome.PreenchimentoId = preenchimentoId;
            context.RespostasDaInscricao.Add(nome);
        }
    }

    // A pergunta é de várias escolhas: com duas edições, cada resposta leva a posição dela.
    private static void AdicionarEdicoes(UniPlusDbContext context, Guid inscricaoId, Guid preenchimentoId, DadosDaInscricaoDoEnem dados)
    {
        if (dados.Edicao is null) return;
        string[] edicoes = dados.OutraEdicao is { } outra ? [dados.Edicao, outra] : [dados.Edicao];
        foreach ((int posicao, string codigo) in edicoes.Index())
        {
            RespostaDaInscricaoRecord edicao = RespostaDaEdicao(inscricaoId, codigo);
            edicao.PreenchimentoId = preenchimentoId;
            edicao.Posicao = edicoes.Length > 1 ? posicao : null;
            context.RespostasDaInscricao.Add(edicao);
        }
    }

    private static RespostaDaInscricaoRecord RespostaDoNome(Guid inscricaoId, string nome) => new()
    {
        Id = Guid.CreateVersion7(),
        InscricaoId = inscricaoId,
        DadoCodigo = ConjuntoBasicoDaInscricao.Nome,
        Origem = OrigemDaResposta.Informada,
        Tipo = TipoDoValorDeResposta.Texto,
        ValorTexto = nome,
    };

    public static async Task TrocarEdicaoAsync(InscricaoDbFixture fixture, Guid inscricaoId, string novaEdicao)
    {
        await using UniPlusDbContext context = fixture.CreateDbContext();
        await context.RespostasDaInscricao
            .Where(r => r.InscricaoId == inscricaoId && r.DadoCodigo == EdicoesDoEnem.Dado)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.ValorCodigo, novaEdicao));
    }

    private static RespostaDaInscricaoRecord RespostaDaEdicao(Guid inscricaoId, string edicao) => new()
    {
        Id = Guid.CreateVersion7(),
        InscricaoId = inscricaoId,
        DadoCodigo = EdicoesDoEnem.Dado,
        Origem = OrigemDaResposta.Informada,
        Tipo = TipoDoValorDeResposta.Opcao,
        ValorCodigo = edicao,
    };
}

internal sealed record DadosDaInscricaoDoEnem(
    Guid ProcessoId, PersonasDeTeste.PessoaFicticia Pessoa, SituacaoInscricao Situacao, string? Edicao)
{
    public string? NumeroDeInscricao { get; init; }
    public Guid? OfertaCursoId { get; init; }
    public Guid? OfertaCursoSegundaOpcaoId { get; init; }
    public Guid? OfertaCursoListaDeEsperaId { get; init; }
    public Guid? VersaoFormularioId { get; init; }
    public string? Nome { get; init; }
    public DateOnly? Nascimento { get; init; }
    public string? OutraEdicao { get; init; }
}
