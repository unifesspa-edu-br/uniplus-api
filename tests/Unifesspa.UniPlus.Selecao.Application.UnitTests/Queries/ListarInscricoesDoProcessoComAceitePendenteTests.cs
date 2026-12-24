namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.InscricoesDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.ListagemDeInscricoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ListarInscricoesDoProcessoComAceitePendenteTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Nome_AceitePendente_OmiteOCampo(bool pendente)
    {
        Guid processoId = Guid.CreateVersion7();
        DecisoesDeAcessoDeTeste persona = Persona(pendente);
        InscricaoDoProcessoDto linha = (await ListarAsync(processoId, persona)).Items.Single();

        linha.Nome?.Valor.Should().Be(pendente ? null : PersonasDeTeste.NomeFernandaDrumond);
    }

    private static DecisoesDeAcessoDeTeste Persona(bool pendente)
    {
        DecisoesDeAcessoDeTeste persona = new("diogo.souza", PermissaoSelecao.InscricoesConsultar, PermissaoSelecao.DadosPessoaisConsultar);
        if (pendente)
        {
            PermissionRequirement requisito = PermissaoSelecao.DadosPessoaisConsultar.Requisito;
            persona.Verificador.AvaliarAsync(requisito, Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>())
                .Returns(DecisaoDeAcessoDeTeste.Tomada(ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente, requisito));
        }

        return persona;
    }

    private static async Task<ListarInscricoesDoProcessoResult> ListarAsync(Guid processoId, DecisoesDeAcessoDeTeste persona)
    {
        InscricaoAdministrativaDeTeste.Mundo mundo = new InscricaoAdministrativaDeTeste(PersonasDeTeste.FernandaDrumond, processoId: processoId)
            .Dado("NOME", "PESSOAL", TipoDeCampo.Texto, null)
            .Montar();
        IInscricaoRepository inscricoes = Inscricoes(processoId);
        IDecisoesDaRequisicao requisicao = Substitute.For<IDecisoesDaRequisicao>();
        ProjetorDaListagemDeInscricoes projetor = new(new ProjetorDeItens(persona.Verificador, requisicao),
            new PortaDePermissaoPorPar<PermissaoSelecao>(), mundo.Processos, mundo.Codecs, new AcessoAsInscricoesExibidas(persona.Verificador));

        return (await ListarInscricoesDoProcessoQueryHandler.Handle(
            new ListarInscricoesDoProcessoQuery(processoId, null, null, 100, PaginationDirection.Next),
            projetor, mundo.Processos, inscricoes, CancellationToken.None)).Value!;
    }
    private static IInscricaoRepository Inscricoes(Guid processoId)
    {
        IInscricaoRepository inscricoes = Substitute.For<IInscricaoRepository>();
        ResumoDaInscricaoDoProcesso resumo = new(
            Guid.CreateVersion7(), "000001", SituacaoInscricao.Enviada, Guid.CreateVersion7(), Guid.CreateVersion7(), null,
            PersonasDeTeste.NomeFernandaDrumond, PersonasDeTeste.FernandaDrumond, DateTimeOffset.UtcNow);
        inscricoes.ListarEnviadasDoProcessoAsync(
            processoId, null, null, 100, PaginationDirection.Next, Arg.Any<DadosPessoaisLidosNaListagem>(), Arg.Any<CancellationToken>())
            .Returns(((IReadOnlyList<ResumoDaInscricaoDoProcesso>)[resumo], ((string SortKey, Guid Id)?)null, ((string SortKey, Guid Id)?)null));
        return inscricoes;
    }

}
