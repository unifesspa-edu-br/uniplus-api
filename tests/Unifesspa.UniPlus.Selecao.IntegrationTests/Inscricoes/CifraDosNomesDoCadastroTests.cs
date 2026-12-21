namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.CenarioDaInscricaoGravada;

[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class CifraDosNomesDoCadastroTests
{
    private readonly CenarioDeInscricaoPublicada _publicado;
    private readonly CenarioDaInscricaoGravada _gravado;

    public CifraDosNomesDoCadastroTests(InscricaoDbFixture fixture)
    {
        _publicado = new(fixture);
        _gravado = new(fixture);
    }

    [Fact]
    public async Task NomesClassificadosNoCadastro_FicamCifradosEVoltamAoTitular()
    {
        await using UniPlusDbContext contexto = _publicado.CriarDbContext();
        ProcessoSeletivo processo = await ProcessoComClassificacaoDoCadastroAsync(contexto);
        (Guid processoId, InscricaoDto inicio) = await _publicado.PublicarEIniciarAsync(contexto, processo, PersonasDeTeste.FernandaDrumond);
        InscricaoRepository repositorio = _publicado.NovoRepositorioDeInscricao(contexto);
        Inscricao inscricao = (await repositorio.ObterPorIdAsync(inicio.Id))!;
        ContextoDaVersaoFixada versao = await CenarioDeInscricaoPublicada.ContextoAsync(contexto, inscricao.Formulario.VersaoFormularioId, processoId);
        await SalvarNomesAsync(contexto, repositorio, inscricao, versao.Admitidas);
        await ConferirGravacaoAsync(inscricao.Id);
        await ConferirLeituraAsync(inscricao.Id);
    }

    private static async Task<ProcessoSeletivo> ProcessoComClassificacaoDoCadastroAsync(UniPlusDbContext contexto)
    {
        string[] codigos = ["NOME", "NOME_SOCIAL", "DESEJA_NOME_SOCIAL"];
        List<DadoCandidato> dados = await contexto.Set<DadoCandidato>().Where(d => codigos.Contains(d.Codigo)).ToListAsync();
        dados.Should().HaveCount(3);
        dados.Where(d => d.Codigo != "DESEJA_NOME_SOCIAL").Select(d => d.ClassificacaoProtecao.Codigo()).Should().OnlyContain(c => c == "IDENTIFICADOR");
        dados.Single(d => d.Codigo == "DESEJA_NOME_SOCIAL").ClassificacaoProtecao.Codigo().Should().Be("PESSOAL");
        DadoColetado[] campos = [.. FormularioDeTeste.DadosBasicos().Where(d => codigos.Contains(d.DadoCodigo))
            .Select(d => DadoColetadoDeTeste.Como(d).ComClassificacao(dados.Single(c => c.Codigo == d.DadoCodigo).ClassificacaoProtecao.Codigo()).Construir())];
        return ProcessosDeInscricaoDeTeste.NovoProcessoDeInscricao(nameof(CifraDosNomesDoCadastroTests), camposAdicionais: campos);
    }

    private static async Task SalvarNomesAsync(UniPlusDbContext contexto, InscricaoRepository repositorio, Inscricao inscricao, RespostasAdmitidas admitidas)
    {
        admitidas.Definicoes["NOME"].Identificador.Should().BeTrue();
        admitidas.Definicoes["NOME_SOCIAL"].Identificador.Should().BeTrue();
        inscricao.Salvar(PreenchimentoDoCandidato.ParaValidacao(OpcoesDeCursoDaInscricao.Reidratar(null, null),
            Respostas(("NOME", PersonasDeTeste.NomeFernandaDrumond), ("NOME_SOCIAL", PersonasDeTeste.NomeKevinCarvalho), ("DESEJA_NOME_SOCIAL", true)), SemGrupos(), []),
            admitidas with { NomeCivilDoLogin = PersonasDeTeste.NomeFernandaDrumond, NomeSocialDoLogin = PersonasDeTeste.NomeKevinCarvalho }, PrecondicaoDe(inscricao)).IsSuccess.Should().BeTrue();
        await repositorio.AtualizarAsync(inscricao, CancellationToken.None);
        await contexto.SaveChangesAsync();
    }

    private async Task ConferirGravacaoAsync(Guid inscricaoId)
    {
        const string consulta = "SELECT codigo_do_dado, valor_texto, valor_cifrado, valor_sim_ou_nao, row_to_json(r)::text AS linha FROM selecao.respostas_da_inscricao r WHERE inscricao_id = @id AND codigo_do_dado IN ('NOME', 'NOME_SOCIAL', 'DESEJA_NOME_SOCIAL')";
        List<(string Codigo, object Texto, object Cifrado, object Booleano, string Linha)> linhas = await _gravado.ConsultarAsync(consulta, inscricaoId, static l => (Codigo: (string)l["codigo_do_dado"], Texto: l["valor_texto"], Cifrado: l["valor_cifrado"], Booleano: l["valor_sim_ou_nao"], Linha: (string)l["linha"]));
        linhas.Should().HaveCount(3);
        foreach ((string Codigo, object Texto, object Cifrado, object Booleano, string Linha) linha in linhas.Where(l => l.Codigo != "DESEJA_NOME_SOCIAL"))
        {
            linha.Texto.Should().Be(DBNull.Value);
            linha.Cifrado.Should().BeOfType<byte[]>();
            Encoding.UTF8.GetString((byte[])linha.Cifrado).Should().NotContain(PersonasDeTeste.NomeFernandaDrumond).And.NotContain(PersonasDeTeste.NomeKevinCarvalho);
            linha.Linha.Should().NotContain(PersonasDeTeste.NomeFernandaDrumond).And.NotContain(PersonasDeTeste.NomeKevinCarvalho);
        }
        linhas.Single(l => l.Codigo == "DESEJA_NOME_SOCIAL").Booleano.Should().Be(true);
        linhas.Single(l => l.Codigo == "DESEJA_NOME_SOCIAL").Cifrado.Should().Be(DBNull.Value);
    }

    private async Task ConferirLeituraAsync(Guid inscricaoId)
    {
        Inscricao inscricao = await _gravado.LerAsync(inscricaoId);
        inscricao.Formulario.Preenchimento.Respostas["NOME"].GetString().Should().Be(PersonasDeTeste.NomeFernandaDrumond);
        inscricao.Formulario.Preenchimento.Respostas["NOME_SOCIAL"].GetString().Should().Be(PersonasDeTeste.NomeKevinCarvalho);
    }
}
