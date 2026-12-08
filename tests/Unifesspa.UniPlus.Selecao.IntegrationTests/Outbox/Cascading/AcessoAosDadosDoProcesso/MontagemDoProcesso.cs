namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.AcessoAosDadosDoProcesso;

using System.Net;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

/// <summary>
/// Monta o processo no banco do host de teste: o rascunho semeado e o processo publicado de verdade, com uma exigência de
/// documento de cada classificação de proteção e o dado de membro de grupo no formulário de inscrição, pelas mesmas
/// requisições administrativas que a produção atende.
/// </summary>
internal sealed class MontagemDoProcesso(CascadingFixture fixture, RequisicoesAutenticadas http)
{
    private static readonly (ClassificacaoDeProtecao Classificacao, string Prefixo, string[] DadosComprovados)[] TiposExigidos =
    [
        (ClassificacaoDeProtecao.Pessoal, TiposDeDocumentoDoCenario.Pessoal, []),
        (ClassificacaoDeProtecao.Sensivel, TiposDeDocumentoDoCenario.Sensivel, [DadosDoCenario.Sensivel]),
        (ClassificacaoDeProtecao.Publico, TiposDeDocumentoDoCenario.Publico, []),
        (ClassificacaoDeProtecao.Interno, TiposDeDocumentoDoCenario.Interno, []),
        (ClassificacaoDeProtecao.Identificador, TiposDeDocumentoDoCenario.Identificador, []),
    ];

    public async Task<Guid> SemearRascunhoAsync(string nome) =>
        (await SemearProcessoAsync(nome)).ProcessoId;

    public async Task<Guid> UnidadeDoProcessoAsync(Guid processoId)
    {
        await using AsyncServiceScope scope = fixture.Factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<UniPlusDbContext>().ProcessosSeletivos.AsNoTracking()
            .Where(p => p.Id == processoId).Select(p => p.UnidadeAdministradoraOrigemId).SingleAsync();
    }

    public async Task<ProcessoPublicado> PublicarAsync(string nome)
    {
        await TiposDeAtoSeeder.SemearAsync(fixture.Factory.Services);
        (Guid processoId, Guid documentoEdital, Guid faseId) = await SemearProcessoAsync(nome);
        string dadoDoGrupo = await SemearDadoIdentificadorDeMembroAsync();
        object[] exigencias = await SemearExigenciasAsync(faseId);
        string rota = $"/api/selecao/processos-seletivos/{processoId}";

        await ExigirSemConteudoAsync(HttpMethod.Put, $"/api/selecao/admin/processos-seletivos/{processoId}/formularios/INSCRICAO/itens", CorposDasRequisicoesDoProcesso.ItensDoFormulario(dadoDoGrupo));
        await ExigirSemConteudoAsync(HttpMethod.Put, $"{rota}/documentos-exigidos", exigencias);
        await ExigirSemConteudoAsync(HttpMethod.Post, $"{rota}/publicacao", CorposDasRequisicoesDoProcesso.CorpoDoAto(documentoEdital));

        return await LerPublicadoAsync(processoId, faseId, dadoDoGrupo);
    }

    private async Task<(Guid ProcessoId, Guid DocumentoEdital, Guid FaseId)> SemearProcessoAsync(string nome)
    {
        await using AsyncServiceScope scope = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        (ProcessoSeletivo processo, DocumentoAPublicar documento) = await ProcessoSeletivoPublicavelSeeder
            .SemearAsync(db, new OpcoesDoProcessoSeletivoPublicavel { Nome = $"{nome} {Guid.CreateVersion7()}" });
        return (processo.Id, documento.Id, processo.CronogramaFases.Single().Id);
    }

    private async Task<object[]> SemearExigenciasAsync(Guid faseId)
    {
        List<object> regras = [];
        foreach ((ClassificacaoDeProtecao classificacao, string prefixo, string[] dadosComprovados) in TiposExigidos)
        {
            Guid tipoId = await SemearTipoAsync(classificacao, prefixo);
            regras.Add(CorposDasRequisicoesDoProcesso.RegraDeDocumento(faseId, tipoId, dadosComprovados));
        }

        return [.. regras];
    }

    private async Task ExigirSemConteudoAsync(HttpMethod metodo, string rota, object corpo)
    {
        using HttpResponseMessage resposta = await http.SendAdminAsync(metodo, rota, corpo);

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
    }

    private async Task<ProcessoPublicado> LerPublicadoAsync(Guid processoId, Guid faseId, string dadoDoGrupo)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext contexto = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid versaoId = await contexto.VersoesConfiguracao.AsNoTracking().Where(v => v.ProcessoSeletivoId == processoId)
            .OrderByDescending(v => v.NumeroVersao).Select(v => v.Id).FirstAsync();
        List<DocumentoExigido> exigidos = await contexto.Set<DocumentoExigido>().AsNoTracking()
            .Where(d => d.ProcessoSeletivoId == processoId).ToListAsync();

        return new ProcessoPublicado(processoId, await UnidadeDoProcessoAsync(processoId), versaoId, faseId, dadoDoGrupo, exigidos);
    }

    private async Task<string> SemearDadoIdentificadorDeMembroAsync()
    {
        string codigo = $"RG_RESPONSAVEL_{Guid.NewGuid():N}"[..30].ToUpperInvariant();
        Result<DadoCandidato> criado = CriacaoDoDado.CriarDoAdministrador(
            new DescritivoDoDado(codigo, "RG do responsável", "Descrição do dado."),
            new DefinicaoDoDado(TipoDoDado.Texto, QuantidadeDeValores.ValorUnico, null, FormatoTexto.Livre, "INSCRICAO", EscopoDado.MembroGrupo, ClassificacaoDeProtecao.Identificador, "Identificação do responsável legal", HipoteseLegalTratamento.CumprimentoObrigacaoLegal));
        criado.IsSuccess.Should().BeTrue(string.Join("; ", criado.Errors.Select(e => e.Error.Message)));
        await GravarNoCatalogoAprovadoAsync(criado.Value!);
        return codigo;
    }

    private async Task<Guid> SemearTipoAsync(ClassificacaoDeProtecao classificacao, string prefixo)
    {
        TipoDocumento tipo = TipoDocumento.Criar(new DeclaracaoDoTipoDocumento(
            $"{prefixo}_{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}", prefixo, null, "SAUDE", ["PDF"], 10 * 1024 * 1024,
            classificacao, "Comprovação documental do candidato.", HipoteseLegalTratamento.CumprimentoObrigacaoLegal)).Value!;
        await GravarNoCatalogoAprovadoAsync(tipo);
        return tipo.Id;
    }

    private async Task GravarNoCatalogoAprovadoAsync<TEntidade>(TEntidade entidade)
        where TEntidade : class
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        db.Add(entidade);
        await db.SaveChangesAsync();
        await db.AprovarCatalogoAsync();
    }
}
