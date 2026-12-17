using System.Windows;
using System.Windows.Controls;
using CentralContabil.App.Infra;
using CentralContabil.Dominio;
using CentralContabil.Dominio.Contratos;

namespace CentralContabil.App.Paginas;

public partial class UsuariosPagina : UserControl, IPagina
{
    private sealed record LinhaUsuario(UsuarioDto U)
    {
        public string Nome => U.Nome + (U.Id == Sessao.Usuario?.Id ? " (você)" : "");
        public string Email => U.Email;
        public string PerfilTexto => Rotulos.De(Rotulos.Perfis, U.Perfil);
        public string SituacaoTexto => U.Ativo ? "Ativo" : "Inativo";
    }

    public UsuariosPagina()
    {
        InitializeComponent();
        Perfil.ItemsSource = Opcao.De(Rotulos.Perfis);
        NovoPerfil.ItemsSource = Opcao.De(Rotulos.Perfis);
        NovoPerfil.SelectedValue = "colaborador";
        Grade.SelectionChanged += (_, _) =>
        {
            if (Grade.SelectedItem is not LinhaUsuario l) return;
            Perfil.SelectedValue = l.U.Perfil;
            Ativo.IsChecked = l.U.Ativo;
        };
    }

    public async Task CarregarAsync() =>
        Grade.ItemsSource = (await Sessao.Api.Get<List<UsuarioDto>>("api/usuarios")).Select(u => new LinhaUsuario(u)).ToList();

    private UsuarioDto? Selecionado()
    {
        if (Grade.SelectedItem is LinhaUsuario l) return l.U;
        MessageBox.Show("Selecione um usuário na tabela.", "Central Contábil");
        return null;
    }

    private async void Alterar_Click(object sender, RoutedEventArgs e)
    {
        if (Selecionado() is not { } u) return;
        if (await Ui.Rodar(() => Sessao.Api.Put($"api/usuarios/{u.Id}", new PedidoAlterarUsuario(Ui.Texto(Perfil), Ativo.IsChecked == true)), "Usuário atualizado."))
            await Ui.Rodar(CarregarAsync);
    }

    private async void Redefinir_Click(object sender, RoutedEventArgs e)
    {
        if (Selecionado() is not { } u) return;
        if (await Ui.Rodar(() => Sessao.Api.Post($"api/usuarios/{u.Id}/senha", new PedidoRedefinirSenha(NovaSenha.Password)),
                $"Senha de {u.Nome} redefinida. As sessões abertas dele foram encerradas."))
            NovaSenha.Clear();
    }

    private async void Criar_Click(object sender, RoutedEventArgs e)
    {
        var p = new PedidoNovoUsuario(NovoNome.Text, NovoEmail.Text, Ui.Texto(NovoPerfil), NovaSenhaInicial.Password);
        if (await Ui.Rodar(() => Sessao.Api.Post<Criado>("api/usuarios", p),
                $"Usuário {p.Nome.Trim()} criado. Passe a senha inicial pessoalmente e peça para trocar em \"Minha conta\"."))
        {
            NovoNome.Clear(); NovoEmail.Clear(); NovaSenhaInicial.Clear();
            await Ui.Rodar(CarregarAsync);
        }
    }
}
