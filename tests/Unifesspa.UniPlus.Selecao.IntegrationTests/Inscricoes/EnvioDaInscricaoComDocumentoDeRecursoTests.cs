namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.CenarioDoDocumentoDeRecurso;

/// <summary>O que o envio, o comprovante, a correção e o encerramento do prazo leem da inscrição não muda quando há documento de recurso.</summary>
[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class EnvioDaInscricaoComDocumentoDeRecursoTests(InscricaoDbFixture fixture)
{
    private readonly CenarioDeInscricaoPublicada _cenario = new(fixture);

    [Fact(DisplayName = "Os documentos avaliados no envio, de onde sai o comprovante, são só os da inscrição")]
    public async Task CarregarParaOEnvio_SemODocumentoDoRecurso()
    {
        Gravado gravado = await GravarAsync(nameof(CarregarParaOEnvio_SemODocumentoDoRecurso));
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        DocumentosEnviadosDaInscricao documentos = new(new DocumentoDaInscricaoRepository(db), Correcoes(db),
            CenarioDeInscricaoPublicada.PermissaoParaAlterarArquivos(ProcessoSeletivoRepositoryDeTeste.Criar(db)));

        ArquivosDaInscricao arquivos = await documentos.CarregarAsync(gravado.InscricaoId, null, CancellationToken.None);

        arquivos.Arquivos.Select(static a => a.Id).Should().Equal(gravado.DaInscricao.Arquivo.Id);
        arquivos.Verificados().Should().ContainSingle();
    }

    [Fact(DisplayName = "A correção pendente lida é a mesma, e o formulário do recurso não recebe correção da inscrição")]
    public async Task ObterCorrecoes_SemOPreenchimentoDoRecurso()
    {
        Gravado gravado = await GravarEnviadaAsync(nameof(ObterCorrecoes_SemOPreenchimentoDoRecurso));
        await GravarCorrecaoAsync(gravado);
        await using UniPlusDbContext db = _cenario.CriarDbContext();

        CorrecoesDaInscricao correcoes = await Correcoes(db).ObterDaInscricaoAsync(gravado.InscricaoId);

        CorrecaoPendente correcao = correcoes.Todas.Should().ContainSingle().Subject;
        correcao.PreenchimentoId.Should().Be(gravado.Preenchimento.Id);
        correcao.ArquivosRetirados.Should().Equal(gravado.DaInscricao.Arquivo.Id);
        correcoes.RecebeCorrecao(FormularioDoRecurso).Should().BeFalse();
    }

    [Fact(DisplayName = "O encerramento do prazo lista só o preenchimento da inscrição e não encontra o do recurso")]
    public async Task ListarParaEncerrar_SemOPreenchimentoDoRecurso()
    {
        Gravado gravado = await GravarEnviadaAsync(nameof(ListarParaEncerrar_SemOPreenchimentoDoRecurso));
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        EncerramentoDoPrazoRepository encerramento = new(db);

        (await ListarAsync(encerramento, gravado, gravado.Preenchimento.FormularioCodigo!)).Should().Equal(gravado.Preenchimento.Id);
        (await ListarAsync(encerramento, gravado, FormularioDoRecurso)).Should().BeEmpty();
        (await encerramento.ObterAsync(gravado.DoRecurso.Documento.PreenchimentoId, CancellationToken.None)).Should().BeNull();
    }

    private static Task<IReadOnlyList<Guid>> ListarAsync(EncerramentoDoPrazoRepository encerramento, Gravado gravado, string formulario) =>
        encerramento.ListarPreenchimentosAsync(gravado.ProcessoId, formulario, CenarioDoEncerramentoDoPrazo.Fim, limite: 10, CancellationToken.None);

    private CorrecaoPendenteRepository Correcoes(UniPlusDbContext db) => new(db, fixture.Encryption, CenarioDeInscricaoPublicada.DentroDoPeriodo);

    private Task<Gravado> GravarAsync(string nome) => new CenarioDoDocumentoDeRecurso(_cenario).GravarAsync(nome);

    // Os dois preenchimentos ficam enviados: assim só o recurso os diferencia nas leituras do que foi enviado.
    private async Task<Gravado> GravarEnviadaAsync(string nome)
    {
        Gravado gravado = await GravarAsync(nome);
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        await db.PreenchimentosDoFormulario.Where(p => p.InscricaoId == gravado.InscricaoId).ExecuteUpdateAsync(static p => p
            .SetProperty(static x => x.Situacao, SituacaoDoPreenchimento.Enviado)
            .SetProperty(static x => x.EnviadoEm, DateTimeOffset.UnixEpoch));
        return gravado;
    }

    private async Task GravarCorrecaoAsync(Gravado gravado)
    {
        (Inscricao inscricao, _) = await _cenario.RelerAsync(gravado.ProcessoId);
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        CorrecaoPendenteRepository repositorio = Correcoes(db);
        CorrecoesDaInscricao correcoes = await repositorio.ObterDaInscricaoAsync(gravado.InscricaoId);
        correcoes.MarcarRetirada(gravado.Preenchimento.FormularioCodigo!, gravado.DaInscricao.Arquivo.Id, inscricao.Formulario);
        await repositorio.GravarAsync(correcoes);
        await db.SaveChangesAsync();
    }
}
