namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.TiposEtapa;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// As regras do domínio sobre o tipo de etapa NOTA_ENEM como a carga do cadastro o entrega: o atributo da origem da nota
/// só vem da carga, e nenhuma operação do domínio o liga. Cada teste lê o tipo num contexto novo e opera só em memória;
/// nenhum grava, porque a linha semeada é compartilhada pela coleção.
/// </summary>
[Collection(ConfiguracaoDbCollection.Name)]
public sealed class TipoDoEnemSemeadoTests
{
    private readonly ConfiguracaoDbFixture _fixture;

    public TipoDoEnemSemeadoTests(ConfiguracaoDbFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact(DisplayName = "O tipo NOTA_ENEM semeado recusa desligar a pontuação, sem mudar nada")]
    public async Task Atualizar_SemPontuacao_Recusa()
    {
        TipoEtapa tipo = await LerTipoDoEnemAsync();
        string nomeLido = tipo.Nome;

        Result result = tipo.Atualizar("Nota do ENEM (renomeada)", null, admitePontuacao: false, admiteEliminacao: true, exigeCorrecaoIndependente: false);

        result.Errors.Should().ContainSingle().Which.Should().Be(new FieldError("admitePontuacao", new DomainError(
            TipoEtapaErrorCodes.NotaDeOrigemNoEnemExigePontuacao,
            "O tipo de etapa com nota de origem no ENEM deve admitir compor a nota final.")));
        (tipo.AdmitePontuacao, tipo.Nome, tipo.NotaDeOrigemNoEnem).Should().Be((true, nomeLido, true));
    }

    [Fact(DisplayName = "A recusa da pontuação no tipo NOTA_ENEM acumula com as violações dos campos")]
    public async Task Atualizar_SemPontuacaoENomeVazio_AcumulaAsDuas()
    {
        TipoEtapa tipo = await LerTipoDoEnemAsync();

        Result result = tipo.Atualizar("", null, admitePontuacao: false, admiteEliminacao: true, exigeCorrecaoIndependente: false);

        result.Errors.Select(erro => erro.Error.Code).Should().Equal(
            TipoEtapaErrorCodes.NomeObrigatorio, TipoEtapaErrorCodes.NotaDeOrigemNoEnemExigePontuacao);
    }

    [Fact(DisplayName = "O tipo NOTA_ENEM aceita mudar nome e eliminação mantendo a pontuação, e a origem da nota não muda")]
    public async Task Atualizar_ComPontuacao_AceitaEMantemAOrigem()
    {
        TipoEtapa tipo = await LerTipoDoEnemAsync();

        Result result = tipo.Atualizar("Nota do ENEM (renomeada)", null, admitePontuacao: true, admiteEliminacao: false, exigeCorrecaoIndependente: false);

        result.IsSuccess.Should().BeTrue();
        (tipo.AdmiteEliminacao, tipo.NotaDeOrigemNoEnem).Should().Be((false, true));
    }

    [Fact(DisplayName = "O tipo NOTA_ENEM recusa exigir correção independente, sem mudar nada")]
    public async Task Atualizar_ComCorrecaoIndependente_Recusa()
    {
        TipoEtapa tipo = await LerTipoDoEnemAsync();

        Result result = tipo.Atualizar("Nota do ENEM", null, true, true, true);

        result.Errors.Should().ContainSingle().Which.Should().Be(new FieldError("exigeCorrecaoIndependente", new DomainError(
            TipoEtapaErrorCodes.CorrecaoIndependenteComNotaDeOrigemNoEnem,
            "O tipo de etapa com nota de origem no ENEM não admite correção independente.")));
        tipo.ExigeCorrecaoIndependente.Should().BeFalse();
    }

    [Fact(DisplayName = "O tipo NOTA_ENEM não pode ser removido")]
    public async Task Desativar_Recusa()
    {
        TipoEtapa tipo = await LerTipoDoEnemAsync();

        Result result = tipo.Desativar();

        result.Error!.Code.Should().Be(TipoEtapaErrorCodes.NotaDeOrigemNoEnemNaoDesativa);
        tipo.Ativo.Should().BeTrue();
    }

    private async Task<TipoEtapa> LerTipoDoEnemAsync()
    {
        await using UniPlusDbContext ctx = _fixture.CreateDbContext(userId: null);
        return await ctx.Set<TipoEtapa>().SingleAsync(tipo => tipo.Codigo == "NOTA_ENEM");
    }
}
