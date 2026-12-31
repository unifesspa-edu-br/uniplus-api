namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

[Collection(SalasDaSessaoNoPostgres.Nome)]
public sealed class ConvidadosDasSalasConsultasTests(SalasDaSessaoFixture fixture)
{
    private static readonly PessoaDaBanca Pessoa = new("emissor", "conta");
    private const string Endereco = "banca@instituicao.test";

    [Fact]
    public async Task ListarPessoas_ParticipacaoSubstituida_ExcluiDaSessaoAnterior()
    {
        await using AgendaPelaRotaDeTeste agenda = await PrepararAsync();
        ConvocacaoDaChamada convocacao = await agenda.NovaConvocacaoAsync();
        Guid origem = await agenda.AgendarAsync(convocacao.Id, porVideoconferencia: true);
        Guid destino = await agenda.AgendarAsync((await agenda.NovaConvocacaoAsync()).Id, porVideoconferencia: true, inicio: AgendaPelaRotaDeTeste.Inicio.AddHours(2));
        ParticipanteDaSessao anterior = await agenda.Cenario.Contexto.ParticipantesDaSessao.SingleAsync(p => p.SessaoId == origem);
        agenda.Cenario.Contexto.ParticipantesDaSessao.Add(ParticipanteDaSessao.Incluir(destino, anterior.AvaliacaoId, anterior.Id, Pessoa, DateTimeOffset.UnixEpoch));
        await agenda.Cenario.Contexto.SaveChangesAsync();
        await using AsyncServiceScope escopo = agenda.Servicos.CreateAsyncScope();
        IAgendaDasBancasRepository repositorio = escopo.ServiceProvider.GetRequiredService<IAgendaDasBancasRepository>();
        (await repositorio.ListarPessoasMarcadasAsync(origem, default)).Should().BeEmpty();
        (await repositorio.ListarPessoasMarcadasAsync(destino, default)).Should().Contain(p => p.ConvocacaoId == convocacao.Id);
    }

    [Fact]
    public async Task ListarPessoas_EnviosDaConvocacao_DevolveEnviadoSemRascunho()
    {
        await using AgendaPelaRotaDeTeste agenda = await PrepararAsync();
        ConvocacaoDaChamada convocacao = await agenda.NovaConvocacaoAsync();
        Guid sessao = await agenda.AgendarAsync(convocacao.Id, porVideoconferencia: true);
        PreenchimentoDoFormularioRecord rascunho = Preenchimento(agenda, convocacao.InscricaoId, convocacao.Id, SituacaoDoPreenchimento.Rascunho);
        PreenchimentoDoFormularioRecord enviado = Preenchimento(agenda, convocacao.InscricaoId, convocacao.Id, SituacaoDoPreenchimento.Enviado);
        enviado.FormularioCodigo = "OUTRO";
        agenda.Cenario.Contexto.PreenchimentosDoFormulario.AddRange(rascunho, enviado);
        await agenda.Cenario.Contexto.SaveChangesAsync();
        await using AsyncServiceScope escopo = agenda.Servicos.CreateAsyncScope();
        IReadOnlyList<PessoaMarcadaNaSessao> pessoas = await escopo.ServiceProvider.GetRequiredService<IAgendaDasBancasRepository>()
            .ListarPessoasMarcadasAsync(sessao, default);
        pessoas.Single().EnviosDaConvocacao.Should().BeEquivalentTo([enviado.Id]);
    }

    [Fact]
    public async Task ListarEnvios_DuasConvocacoes_SeparaEnviosEExcluiRascunho()
    {
        await using AgendaPelaRotaDeTeste agenda = await PrepararAsync();
        ConvocacaoDaChamada primeira = await agenda.NovaConvocacaoAsync();
        ConvocacaoDaChamada segunda = await agenda.NovaConvocacaoAsync();
        PreenchimentoDoFormularioRecord envio = Preenchimento(agenda, primeira.InscricaoId, primeira.Id, SituacaoDoPreenchimento.Enviado);
        PreenchimentoDoFormularioRecord outro = Preenchimento(agenda, segunda.InscricaoId, segunda.Id, SituacaoDoPreenchimento.Enviado);
        PreenchimentoDoFormularioRecord rascunho = Preenchimento(agenda, primeira.InscricaoId, primeira.Id, SituacaoDoPreenchimento.Rascunho);
        rascunho.FormularioCodigo = "OUTRO";
        agenda.Cenario.Contexto.PreenchimentosDoFormulario.AddRange(envio, outro, rascunho);
        await agenda.Cenario.Contexto.SaveChangesAsync();
        await using AsyncServiceScope escopo = agenda.Servicos.CreateAsyncScope();
        IReadOnlyList<PessoaMarcadaNaSessao> lidas = await escopo.ServiceProvider.GetRequiredService<IAgendaDasBancasRepository>()
            .ListarEnviosDasConvocacoesAsync([primeira.Id, segunda.Id], default);
        lidas.Single(p => p.ConvocacaoId == primeira.Id).EnviosDaConvocacao.Should().BeEquivalentTo([envio.Id]);
        lidas.Single(p => p.ConvocacaoId == segunda.Id).EnviosDaConvocacao.Should().BeEquivalentTo([outro.Id]);
    }

    [Fact]
    public async Task ListarConfirmacoes_DuasConvocacoes_DevolveSomenteAsSolicitadas()
    {
        await using AgendaPelaRotaDeTeste agenda = await PrepararAsync();
        ConvocacaoDaChamada primeira = await agenda.NovaConvocacaoAsync();
        ConvocacaoDaChamada segunda = await agenda.NovaConvocacaoAsync();
        ConfirmacaoDoEmailDaBanca uma = Confirmacao(primeira);
        ConfirmacaoDoEmailDaBanca outra = Confirmacao(segunda);
        agenda.Cenario.Contexto.AddRange(uma, outra);
        await agenda.Cenario.Contexto.SaveChangesAsync();
        await using AsyncServiceScope escopo = agenda.Servicos.CreateAsyncScope();
        IConfirmacaoDoEmailDaBancaRepository repositorio = escopo.ServiceProvider.GetRequiredService<IConfirmacaoDoEmailDaBancaRepository>();
        (await repositorio.ListarDasConvocacoesAsync([primeira.Id, segunda.Id], default)).Select(c => c.Id).Should().BeEquivalentTo([uma.Id, outra.Id]);
        (await repositorio.ListarDasConvocacoesAsync([primeira.Id], default)).Select(c => c.Id).Should().Equal(uma.Id);
    }

    private static ConfirmacaoDoEmailDaBanca Confirmacao(ConvocacaoDaChamada convocacao) =>
        ConfirmacaoDoEmailDaBanca.Pedir(Guid.NewGuid(), new(convocacao.InscricaoId, convocacao.Id, 1,
            "pessoa@gmail.com", Guid.NewGuid()), [1, 2, 3], new(DateTimeOffset.UnixEpoch, TimeSpan.FromHours(1), 3));

    [Fact]
    public async Task ListarEmails_IdentidadeEEnderecoInstitucional_DevolveApenasEnderecoDecifrado()
    {
        await using AgendaPelaRotaDeTeste agenda = await PrepararAsync();
        await using AsyncServiceScope escopo = agenda.Servicos.CreateAsyncScope();
        ContatoDaPessoaNoProcessoRepository repositorio = new(agenda.Cenario.Contexto, escopo.ServiceProvider.GetRequiredService<IUniPlusEncryptionService>());
        ContatoDaPessoaNoProcesso contato = ContatoDaPessoaNoProcesso.Criar(agenda.Cenario.ProcessoId, Pessoa,
            ContatoInformado.Criar("(94) 99999-0000", "contato@exemplo.test").Value!);
        contato.GravarEmailInstitucional(Email.Criar(Endereco).Value!);
        await repositorio.GravarAsync(contato, default);
        await agenda.Cenario.Contexto.SaveChangesAsync();
        (await repositorio.ListarEmailsInstitucionaisAsync(agenda.Cenario.ProcessoId, [Pessoa], default)).Select(e => e.Valor).Should().Equal(Endereco);
        (await repositorio.ListarEmailsInstitucionaisAsync(agenda.Cenario.ProcessoId, [new("outro", Pessoa.ContaId)], default)).Should().BeEmpty();
    }

    [Fact]
    public async Task ListarEmails_SemEnderecoInstitucional_NaoDevolveContato()
    {
        await using AgendaPelaRotaDeTeste agenda = await PrepararAsync();
        await using AsyncServiceScope escopo = agenda.Servicos.CreateAsyncScope();
        ContatoDaPessoaNoProcessoRepository repositorio = new(agenda.Cenario.Contexto, escopo.ServiceProvider.GetRequiredService<IUniPlusEncryptionService>());
        await repositorio.GravarAsync(ContatoDaPessoaNoProcesso.Criar(agenda.Cenario.ProcessoId, Pessoa,
            ContatoInformado.Criar("(94) 99999-0000", "contato@exemplo.test").Value!), default);
        await agenda.Cenario.Contexto.SaveChangesAsync();
        (await repositorio.ListarEmailsInstitucionaisAsync(agenda.Cenario.ProcessoId, [Pessoa], default)).Should().BeEmpty();
    }

    private async Task<AgendaPelaRotaDeTeste> PrepararAsync()
    {
        AgendaPelaRotaDeTeste agenda = await AgendaPelaRotaDeTeste.CriarNoHostAsync(fixture, fixture.Factory, porVideoconferencia: true);
        await agenda.ConcederAsync(PermissaoSelecao.SessoesDaBancaAgendar, PermissaoSelecao.BancasIndicar);
        return agenda;
    }

    private static PreenchimentoDoFormularioRecord Preenchimento(AgendaPelaRotaDeTeste agenda, Guid inscricao, Guid convocacao, SituacaoDoPreenchimento situacao) => new()
    {
        Id = Guid.CreateVersion7(),
        InscricaoId = inscricao,
        ConvocacaoId = convocacao,
        ModalidadeCodigo = "AC",
        ModalidadeNome = "Ampla concorrência",
        FormularioCodigo = "CONVOCACAO",
        FaseChave = "INSCRICAO",
        VersaoConfiguracaoId = agenda.Cenario.VersaoId,
        Motivo = MotivoDoPreenchimento.Formulario,
        Situacao = situacao,
        CreatedAt = DateTimeOffset.UnixEpoch,
        EnviadoEm = situacao == SituacaoDoPreenchimento.Enviado ? DateTimeOffset.UnixEpoch : null,
        EnviadoPor = situacao == SituacaoDoPreenchimento.Enviado ? "conta" : null,
    };
}
