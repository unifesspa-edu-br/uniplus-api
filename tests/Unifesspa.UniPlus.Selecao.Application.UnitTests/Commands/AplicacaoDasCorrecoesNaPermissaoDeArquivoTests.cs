namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class AplicacaoDasCorrecoesNaPermissaoDeArquivoTests
{
    [Fact]
    public async Task Permissao_InscricaoOriginal_ConsideraOcorrenciaDaCorrecao()
    {
        CenarioDosDocumentosDaInscricaoDeTeste cenario = new();
        Inscricao inscricao = cenario.ComFormularioEnviado();
        string codigo = cenario.Certidao.FormularioCodigo.Valor;
        FormularioDaInscricao original = ComGrupo(inscricao.Formulario, codigo, []);
        Inscricao enviada = Inscricao.Reidratar(inscricao.Id, inscricao.ProcessoSeletivoId, inscricao.Titular, inscricao.Estado,
            original, inscricao.Revisao, new DatasDeGravacaoDaInscricao(default, null));
        CorrecoesDaInscricao correcoes = new(enviada.Id, new Dictionary<string, Guid> { [codigo] = Guid.NewGuid() }, []);
        correcoes.Distribuir(ComGrupo(original, codigo, [new OcorrenciaDeGrupoInscricao("pessoa-1", new Dictionary<string, JsonElement>())]), original);
        PermissaoParaAlterarArquivos permissao = await cenario.ResolverPermissao().ResolverAsync(enviada, correcoes, DivulgacaoDeTeste.DentroDoPeriodo, CancellationToken.None);
        permissao.RecusaDaOcorrencia(codigo, "DEPENDENTES", "pessoa-1").Should().BeNull();
    }

    private static FormularioDaInscricao ComGrupo(FormularioDaInscricao formulario, string codigo, IReadOnlyList<OcorrenciaDeGrupoInscricao> ocorrencias)
    {
        FormulariosDasRespostas formularios = new([], [new("DEPENDENTES", codigo)], [new(codigo, "INSCRICAO")]);
        PreenchimentoDoCandidato preenchimento = PreenchimentoDoCandidato.Criar(formulario.Preenchimento.Opcoes,
            formulario.Preenchimento.Respostas, new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> { ["DEPENDENTES"] = ocorrencias }, []);
        return FormularioDaInscricao.Reidratar(formulario.VersaoFormularioId, preenchimento, new Dictionary<string, JsonElement>(),
            new Dictionary<string, DefinicaoDaResposta>(), formularios);
    }
}
